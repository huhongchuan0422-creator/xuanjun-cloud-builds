package com.xuanjun.customer.review;

import android.app.Activity;
import android.view.View;
import java.util.Arrays;
import java.util.List;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.BooleanSupplier;
import org.webrtc.Camera1Enumerator;
import org.webrtc.Camera2Enumerator;
import org.webrtc.CameraEnumerator;
import org.webrtc.EglBase;
import org.webrtc.SurfaceViewRenderer;

/** Built only with the reviewed ARM64 WebRTC payload. */
final class MeetingMediaBinding implements NativeMeetingController.Media {
    static NativeMeetingController.Media create(Activity activity, BooleanSupplier authorized,
                                                 NativeMeetingController.MediaEvents events) {
        try {
            System.loadLibrary("jingle_peerconnection_so");
            return new MeetingMediaBinding(activity, authorized, events);
        } catch (RuntimeException | LinkageError unavailable) {
            return null;
        }
    }

    private final Activity activity;
    private final AndroidNativeMeetingMedia engine;
    private final EglBase renderContext;
    private final Map<String, SurfaceViewRenderer> views = new LinkedHashMap<>();
    private final AtomicBoolean closed = new AtomicBoolean();

    private MeetingMediaBinding(Activity activity, BooleanSupplier authorized,
                                NativeMeetingController.MediaEvents events) {
        this.activity = activity;
        renderContext = EglBase.create();
        engine = new AndroidNativeMeetingMedia(activity, authorized, new AndroidNativeMeetingMedia.Events() {
            @Override public void signal(String peer, String envelope) { events.signal(peer, envelope); }
            @Override public void state(String peer, AndroidNativeMeetingMedia.State state) {
                if (state == AndroidNativeMeetingMedia.State.PEER_LEFT)
                    activity.runOnUiThread(() -> remove(peer));
                if (state == AndroidNativeMeetingMedia.State.CLOSED)
                    activity.runOnUiThread(() -> {
                        for (SurfaceViewRenderer view:views.values()) view.release();
                        views.clear();
                        renderContext.release();
                    });
                events.state(peer,state.name());
            }
        },renderContext.getEglBaseContext());
    }

    @Override public CompletableFuture<Void> start(NativeMeetingSignaling.Snapshot room) {
        return engine.start(room);
    }
    @Override public CompletableFuture<Void> accept(NativeMeetingSignaling.Poll batch) {
        return engine.accept(batch);
    }
    @Override public CompletableFuture<Void> microphone(boolean enabled) {
        return engine.microphone(enabled);
    }
    @Override public CompletableFuture<Void> camera(boolean enabled,String device) {
        return engine.camera(enabled, device, 640, 480, 20);
    }
    @Override public List<String> cameras(){
        CameraEnumerator found = Camera2Enumerator.isSupported(activity) ?
            new Camera2Enumerator(activity) : new Camera1Enumerator(true);
        return Arrays.asList(found.getDeviceNames());
    }
    @Override public View renderer(String peer) {
        if (closed.get()) return null;
        SurfaceViewRenderer view = views.get(peer);
        if (view == null) {
            view = new SurfaceViewRenderer(activity);
            try { view.init(renderContext.getEglBaseContext(), null); }
            catch (RuntimeException unavailable) { view.release(); return null; }
            views.put(peer, view);
            engine.remoteVideo(peer, view);
        }
        return view;
    }
    private void remove(String peer) {
        SurfaceViewRenderer view = views.remove(peer);
        if (view != null) view.release();
    }
    @Override public void close() {
        if (closed.compareAndSet(false,true)) engine.close();
    }
}
