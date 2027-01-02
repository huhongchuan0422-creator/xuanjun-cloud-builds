package com.xuanjun.customer.review;

import android.app.Activity;
import android.view.View;
import com.xuanjun.mobile.CenterApi;
import java.io.IOException;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.BooleanSupplier;
import org.json.JSONArray;

/** One UI visit to one verified enterprise meeting room. */
final class NativeMeetingController implements AutoCloseable {
    private static final String INCOMING_STATUS = "收到本会话的通话邀请";
    interface Media extends AutoCloseable {
        CompletableFuture<Void> start(NativeMeetingSignaling.Snapshot room);
        CompletableFuture<Void> accept(NativeMeetingSignaling.Poll batch);
        CompletableFuture<Void> microphone(boolean enabled);
        CompletableFuture<Void> camera(boolean enabled, String device);
        List<String> cameras();
        View renderer(String peer);
        void close();
    }

    interface MediaEvents {
        void signal(String target, String envelope);
        void state(String peer, String state);
    }

    private final Activity activity;
    private final NativeMeetingSignaling signaling;
    private final ScheduledExecutorService worker = Executors.newSingleThreadScheduledExecutor(r ->
        new Thread(r, "U1-meeting-signaling"));
    private final AtomicBoolean closed = new AtomicBoolean();
    private final Media media;
    private final Runnable changed;
    final String roomTitle;
    final Map<String, String> peers = new LinkedHashMap<>();
    final Set<String> videoFrames = new HashSet<>();
    volatile NativeMeetingSignaling.Snapshot room;
    volatile boolean busy, joined, microphone, camera;
    volatile int invitationRevision;
    volatile String status;
    List<NativeMeetingSignaling.Candidate> candidates = Collections.emptyList();
    JSONArray history;
    private volatile boolean starting;
    private String requestId;
    private Set<String> requested;

    NativeMeetingController(Activity activity, String roomTitle, NativeMeetingSignaling signaling,
                            Runnable changed) {
        this.activity = activity;
        this.roomTitle = roomTitle;
        this.signaling = signaling;
        this.changed = changed;
        this.media = MeetingMediaBinding.create(activity, activeAuthority(), new MediaEvents() {
            @Override public void signal(String target, String envelope) {
                enqueue(() -> {
                    try { signaling.signal(target, envelope); }
                    catch (CenterApi.AccessDenied denied) { authorityEnded(); }
                    catch (Exception unavailable) { display("会议协商暂未送达。"); }
                });
            }
            @Override public void state(String peer, String state) { mediaState(peer, state); }
        });
        status = media == null ? "此版本未提供可用的原生通话组件。" : "会议未开始";
    }

    boolean available() { return media != null && !closed.get(); }
    boolean incoming() {
        NativeMeetingSignaling.Snapshot current=room;
        return current != null && "ringing".equals(current.self().state);
    }
    boolean canJoin() { return room != null && !joined && !starting; }
    boolean preparing() { return busy || starting; }
    void listen() {
        if (available()) worker.scheduleWithFixedDelay(this::poll, 0, 550, TimeUnit.MILLISECONDS);
    }

    private BooleanSupplier activeAuthority() {
        return () -> !closed.get() && signaling.authorized();
    }

    void loadChoices() {
        run(() -> {
            List<NativeMeetingSignaling.Candidate> people = signaling.candidates();
            JSONArray recent;
            try { recent = signaling.history(); }
            catch (CenterApi.AccessDenied denied) { throw denied; }
            catch (Exception unavailable) { recent = null; }
            final JSONArray receivedHistory = recent;
            ui(() -> {
                candidates = people;
                history = receivedHistory;
                status = people.isEmpty() ? "当前没有可邀请的成员。" : "请选择参会人";
            });
        }, "暂时无法读取邀请成员或历史。");
    }

    void invite(Set<String> targets, int expectedRevision) {
        Set<String> selected = new HashSet<>(targets);
        if (selected.isEmpty()) return;
        run(() -> {
            if (expectedRevision != invitationRevision || incoming()) {
                display("通话邀请已变化，请重新核对。");
                return;
            }
            if (!selected.equals(requested)) {
                requested = selected;
                requestId = java.util.UUID.randomUUID().toString();
            }
            NativeMeetingSignaling.Snapshot invited = signaling.invite(requestId, requested);
            requestId = null;
            requested = null;
            room = invited;
            invitationRevision++;
            ui(() -> {});
            if (!joined) joinWire();
        }, "邀请未确认，请检查会议权限后重试。");
    }

    void startAll(int expectedRevision) {
        run(() -> {
            if (room != null || expectedRevision != invitationRevision) {
                display("通话已变化，未发起呼叫。");
                return;
            }
            room = signaling.start();
            joinWire();
        }, "未能建立本房间会议。");
    }

    void join(String expectedCall) {
        run(() -> {
            if (room == null || !room.call.equals(expectedCall) || joined) {
                display("通话邀请已变化，请重新核对。");
                return;
            }
            joinWire();
        }, "会议未能接通。");
    }

    private void joinWire() throws Exception {
        room = signaling.join();
        starting = true;
        display("正在接入会议。麦克风与摄像头均未开启。");
        media.start(room).whenComplete((ignored, failure) -> enqueue(() -> {
            starting = false;
            if (failure != null) {
                finish("原生媒体未能启动，已退出会议。");
                return;
            }
            joined = true;
            display("已加入会议，等待媒体连接。");
        }));
    }

    void consent(NativeMeetingSignaling.Snapshot expected, boolean transcription, boolean ai) {
        run(() -> {
            NativeMeetingSignaling.Snapshot now = room;
            if (!joined || now == null || !expected.call.equals(now.call) ||
                !sameParticipants(expected, now)) {
                display("参会人或同意状态已变化，请重新核对。");
                return;
            }
            NativeMeetingSignaling.Snapshot reply = signaling.consent(transcription, ai);
            if (closed.get()) return;
            room = reply;
            display(reply.self().aiConsent != ai ? "会议 AI 同意状态未确认，请核对。" :
                !transcription ? "已撤回转写和会议 AI 同意。" :
                ai ? "已同意会议 AI 使用确认的选文。" :
                expected.self().aiConsent ? "已撤回会议 AI 同意，保留转写同意。" : "已同意会议转写。");
        }, "同意状态变更未确认，请核对后重试。");
    }

    List<String> cameras() {
        if (!available() || !joined) return Collections.emptyList();
        try { return new ArrayList<>(media.cameras()); }
        catch (RuntimeException unavailable) { return Collections.emptyList(); }
    }

    void microphone(boolean wanted) {
        if (available() && joined) media.microphone(wanted).whenComplete((result, error) -> {
            if (error != null) display("无法调整麦克风。");
        });
    }

    void camera(boolean wanted, String device) {
        if (available() && joined) media.camera(wanted, device).whenComplete((result, error) -> {
            if (error != null) display("无法调整摄像头。");
        });
    }

    View renderer(String peer) {
        return available() && joined ? media.renderer(peer) : null;
    }

    private int checks;
    private boolean reading;
    private void poll() {
        if (closed.get() || starting || reading) return;
        if (!signaling.authorized()) {
            authorityEnded();
            return;
        }
        try {
            if (!joined) {
                if (checks++ % 6 != 0) return;
                NativeMeetingSignaling.Snapshot next = signaling.checkIncoming();
                if (next != null) {
                    NativeMeetingSignaling.Snapshot before = room;
                    room = next;
                    boolean newInvitation = before == null || !before.call.equals(next.call);
                    if (newInvitation) invitationRevision++;
                    activity.runOnUiThread(() -> {
                        NativeMeetingSignaling.Snapshot current = room;
                        if (closed.get() || current == null || !next.call.equals(current.call) ||
                            !"ringing".equals(current.self().state)) return;
                        if (!newInvitation && INCOMING_STATUS.equals(status)) return;
                        status = INCOMING_STATUS;
                        changed.run();
                    });
                } else if (incoming()) {
                    room = null;
                    invitationRevision++;
                    display("通话邀请已结束。");
                }
                return;
            }
            NativeMeetingSignaling.Snapshot polledRoom = room;
            NativeMeetingSignaling.Poll batch = signaling.poll();
            reading = true;
            media.accept(batch).whenComplete((ignored, failure) -> enqueue(() -> {
                reading = false;
                if (failure != null) {
                    finish("无法接收当前会议的媒体信令，已退出。");
                    return;
                }
                try {
                    signaling.acknowledge(batch);
                    // A consent or invite receipt may be newer than the media batch.
                    if (room != polledRoom) return;
                    NativeMeetingSignaling.Snapshot before = room;
                    room = batch.snapshot;
                    if (!sameParticipants(before, room)) ui(() -> {});
                    if ("会议状态暂未核对，正在重试。".equals(status)) display("已重新核对会议状态。");
                } catch (Exception unavailable) {
                    authorityEnded();
                }
            }));
        } catch (CenterApi.AccessDenied denied) {
            authorityEnded();
        } catch (Exception unavailable) {
            display(joined ? "会议状态暂未核对，正在重试。" : "暂时无法核对会议状态。");
        }
    }

    private static boolean sameParticipants(NativeMeetingSignaling.Snapshot first, NativeMeetingSignaling.Snapshot next) {
        if (first == null || first.aiConsentAvailable != next.aiConsentAvailable ||
            !first.participants.keySet().equals(next.participants.keySet())) return false;
        for (NativeMeetingSignaling.Participant value : next.participants.values()) {
            NativeMeetingSignaling.Participant previous = first.participants.get(value.id);
            if (!previous.name.equals(value.name) || !previous.state.equals(value.state) ||
                previous.consent != value.consent || previous.aiConsent != value.aiConsent) return false;
        }
        return true;
    }

    private void mediaState(String peer, String state) {
        ui(() -> {
            if (peer != null) {
                if ("REMOTE_VIDEO_FRAMES_AVAILABLE".equals(state)) videoFrames.add(peer);
                else {
                    peers.put(peer, state);
                    if ("PEER_LEFT".equals(state)||"PEER_FAILED".equals(state)) videoFrames.remove(peer);
                }
                return;
            }
            switch (state) {
                case "MICROPHONE_ENABLED": microphone = true; status = "麦克风已开启"; break;
                case "MICROPHONE_OFF": microphone = false; status = "麦克风已关闭"; break;
                case "MICROPHONE_FAILED":
                case "MICROPHONE_PERMISSION_REQUIRED": microphone = false; status = "麦克风不可用"; break;
                case "CAMERA_STARTING": camera = true; status = "正在启动摄像头"; break;
                case "CAMERA_FRAMES_AVAILABLE": camera = true; status = "本机摄像头已有画面"; break;
                case "CAMERA_OFF": camera = false; status = "摄像头已关闭"; break;
                case "CAMERA_FAILED":
                case "CAMERA_PERMISSION_REQUIRED": camera = false; status = "摄像头不可用"; break;
                case "PLAYBACK_FAILED": status = "当前设备无法播放会议音频"; break;
                default: break;
            }
        });
        if ("AUTHORIZATION_ENDED".equals(state)) authorityEnded();
    }

    private interface Work { void run() throws Exception; }

    private void run(Work work, String failure) {
        if (!available() || busy || starting) return;
        busy = true;
        changed.run();
        enqueue(() -> {
            try { work.run(); }
            catch (CenterApi.AccessDenied denied) { authorityEnded(); }
            catch (Exception unavailable) { display(failure); }
            finally { ui(() -> busy = false); }
        });
    }

    private void enqueue(Runnable task) {
        if (closed.get()) return;
        try { worker.execute(() -> { if (!closed.get()) task.run(); }); }
        catch (RejectedExecutionException stopped) { /* This visit ended already. */ }
    }

    private void display(String value) { ui(() -> status = value); }

    private void ui(Runnable task) {
        activity.runOnUiThread(() -> {
            if (closed.get()) return;
            task.run();
            changed.run();
        });
    }

    private void authorityEnded() { finish("会议授权已结束，已停止本机通话。"); }

    void end() { finish("已停止本机通话。"); }

    private void finish(String message) {
        if (!closed.compareAndSet(false, true)) return;
        if (media != null) media.close();
        signaling.stop();
        worker.execute(() -> {
            try { signaling.leave(); }
            catch (Exception unavailable) { /* The original room expires inactive members. */ }
        });
        worker.shutdown();
        activity.runOnUiThread(() -> {
            busy = false;
            joined = microphone = camera = false;
            room = null;
            videoFrames.clear();
            status = message;
            changed.run();
        });
    }

    @Override public void close() { end(); }
}
