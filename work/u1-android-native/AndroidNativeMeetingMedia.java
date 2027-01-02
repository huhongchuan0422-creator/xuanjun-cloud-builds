package com.xuanjun.customer.review;

import android.Manifest;
import android.content.Context;
import android.content.pm.PackageManager;
import java.io.IOException;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.BooleanSupplier;
import org.json.JSONObject;
import org.webrtc.AddIceObserver;
import org.webrtc.AudioSource;
import org.webrtc.AudioTrack;
import org.webrtc.Camera1Enumerator;
import org.webrtc.Camera2Enumerator;
import org.webrtc.CameraEnumerator;
import org.webrtc.CameraVideoCapturer;
import org.webrtc.DefaultVideoDecoderFactory;
import org.webrtc.DefaultVideoEncoderFactory;
import org.webrtc.EglBase;
import org.webrtc.IceCandidate;
import org.webrtc.MediaConstraints;
import org.webrtc.MediaStream;
import org.webrtc.MediaStreamTrack;
import org.webrtc.PeerConnection;
import org.webrtc.PeerConnectionFactory;
import org.webrtc.RtpReceiver;
import org.webrtc.RtpSender;
import org.webrtc.RtpTransceiver;
import org.webrtc.SdpObserver;
import org.webrtc.SessionDescription;
import org.webrtc.SurfaceTextureHelper;
import org.webrtc.VideoSink;
import org.webrtc.VideoSource;
import org.webrtc.VideoTrack;
import org.webrtc.audio.JavaAudioDeviceModule;

/** Optional libwebrtc media only. The host owns verified call signaling and Android permission prompts. */
final class AndroidNativeMeetingMedia implements AutoCloseable {
    enum State {
        CONNECTING, TRANSPORT_CONNECTED, RECONNECTING, PEER_FAILED, PEER_LEFT, SIGNAL_REJECTED,
        MICROPHONE_OFF, MICROPHONE_ENABLED, MICROPHONE_PERMISSION_REQUIRED, MICROPHONE_FAILED,
        CAMERA_OFF, CAMERA_STARTING, CAMERA_FRAMES_AVAILABLE, CAMERA_PERMISSION_REQUIRED, CAMERA_FAILED,
        PLAYBACK_FAILED,
        REMOTE_VIDEO_FRAMES_AVAILABLE, AUTHORIZATION_ENDED, MEDIA_UNAVAILABLE, CLOSED
    }

    interface Events {
        // Enqueue on the host's ordered signaling worker; do not block or retain after the scope ends.
        void signal(String peer, String envelope);
        void state(String peer, State state);
    }

    // Same pending-before-description bound as the Windows native meeting peer.
    private static final int PENDING_ICE = 128;
    private final Context app;
    private final BooleanSupplier currentAuthorization;
    private final Events events;
    private final EglBase.Context rendererContext;
    private final ExecutorService worker = Executors.newSingleThreadExecutor(r -> new Thread(r, "U1-meeting-media"));
    private final AtomicBoolean stopped = new AtomicBoolean();
    private final Map<String, Peer> peers = new LinkedHashMap<>();
    private PeerConnectionFactory factory;
    private EglBase egl;
    private NativeMeetingSignaling.Snapshot room;
    private List<PeerConnection.IceServer> ice = new ArrayList<>();
    private AudioSource audioSource;
    private AudioTrack microphone;
    private VideoSource videoSource;
    private VideoTrack cameraTrack;
    private CameraVideoCapturer camera;
    private SurfaceTextureHelper cameraTexture;
    private long cameraEpoch;

    AndroidNativeMeetingMedia(Context context, BooleanSupplier currentAuthorization, Events events) {
        this(context,currentAuthorization,events,null);
    }

    AndroidNativeMeetingMedia(Context context, BooleanSupplier currentAuthorization, Events events,
                              EglBase.Context rendererContext) {
        app = Objects.requireNonNull(context).getApplicationContext();
        // Match the host's current account, call, membership and room grant in memory only.
        // This predicate must be thread-safe, nonblocking and perform no I/O.
        this.currentAuthorization = Objects.requireNonNull(currentAuthorization);
        this.events = Objects.requireNonNull(events);
        this.rendererContext = rendererContext;
    }

    CompletableFuture<Void> start(NativeMeetingSignaling.Snapshot joined) {
        return submit(() -> {
            if (room != null || joined == null || !joined.self().joined())
                throw new IOException("Verified joined meeting required");
            try {
                initialize();
                apply(joined);
            } catch (Exception | LinkageError failure) {
                events.state(null, State.MEDIA_UNAVAILABLE);
                close();
                throw failure;
            }
            events.state(null, State.MICROPHONE_OFF);
            events.state(null, State.CAMERA_OFF);
        });
    }

    /** Acknowledge the signaling poll only after this future succeeds. */
    CompletableFuture<Void> accept(NativeMeetingSignaling.Poll batch) {
        return submit(() -> {
            if (room == null || batch == null) throw new IOException("Meeting media not started");
            apply(batch.snapshot);
            for (NativeMeetingSignaling.Signal event : batch.signals) {
                Peer peer = peers.get(event.source);
                if (peer == null || !peer.live.get()) throw new IOException("Meeting peer is unavailable");
                if (event.index <= peer.lastSignal) continue;
                peer.receive(new JSONObject(event.envelope));
                peer.lastSignal = event.index;
            }
        });
    }

    /** Call only after an explicit user action. This component never requests a permission. */
    CompletableFuture<Void> microphone(boolean enabled) {
        return submit(() -> {
            requireStarted();
            if (!enabled || !permitted(Manifest.permission.RECORD_AUDIO)) {
                stopMicrophone(enabled ? State.MICROPHONE_PERMISSION_REQUIRED : State.MICROPHONE_OFF);
                return;
            }
            if (microphone != null) return;
            try {
                audioSource = factory.createAudioSource(new MediaConstraints());
                microphone = factory.createAudioTrack("u1-meeting-audio", audioSource);
                microphone.setEnabled(true);
                for (Peer peer : peers.values()) peer.publishTracks();
                events.state(null, State.MICROPHONE_ENABLED);
            } catch (RuntimeException unavailable) {
                stopMicrophone(State.MICROPHONE_FAILED);
            }
        });
    }

    /** Starts the explicitly selected camera only. No switch to a different camera on failure. */
    CompletableFuture<Void> camera(boolean enabled, String device, int width, int height, int fps) {
        return submit(() -> {
            requireStarted();
            if (!enabled || !permitted(Manifest.permission.CAMERA)) {
                stopCamera(enabled ? State.CAMERA_PERMISSION_REQUIRED : State.CAMERA_OFF);
                return;
            }
            if (camera != null) throw new IOException("Stop the current meeting camera first");
            if (device == null || width <= 0 || height <= 0 || fps <= 0)
                throw new IOException("Choose camera and capture format");
            startCamera(device, width, height, fps);
        });
    }

    /** The host owns its renderer. A null sink detaches it. */
    CompletableFuture<Void> remoteVideo(String peerId, VideoSink sink) {
        return submit(() -> {
            Peer peer = peers.get(peerId);
            if (peer == null) throw new IOException("Unknown meeting peer");
            peer.sink = sink;
            peer.refreshRenderer();
        });
    }

    /** Restart only the designated offerer's failed link. Joint room signaling is unchanged. */
    CompletableFuture<Void> restart(String peerId) {
        return submit(() -> {
            Peer peer = peers.get(peerId);
            if (peer == null || !peer.offerer || peer.settingDescription ||
                peer.connection.signalingState() != PeerConnection.SignalingState.STABLE)
                throw new IOException("Meeting peer cannot restart yet");
            peer.localIce.clear();
            peer.localSent = false;
            peer.remoteSet = false;
            peer.expectAnswer = true;
            MediaConstraints options = new MediaConstraints();
            options.mandatory.add(new MediaConstraints.KeyValuePair("IceRestart", "true"));
            peer.createLocal(false, options);
        });
    }

    private void initialize() {
        egl = rendererContext==null?EglBase.create():EglBase.create(rendererContext,EglBase.CONFIG_PLAIN);
        PeerConnectionFactory.initialize(PeerConnectionFactory.InitializationOptions
                .builder(app).setEnableInternalTracer(false).createInitializationOptions());
        JavaAudioDeviceModule audio = JavaAudioDeviceModule.builder(app)
                .setEnableVolumeLogger(false)
                .setAudioRecordErrorCallback(new JavaAudioDeviceModule.AudioRecordErrorCallback() {
                    @Override public void onWebRtcAudioRecordInitError(String detail) { microphoneFailed(); }
                    @Override public void onWebRtcAudioRecordStartError(
                            JavaAudioDeviceModule.AudioRecordStartErrorCode code, String detail) {
                        microphoneFailed();
                    }
                    @Override public void onWebRtcAudioRecordError(String detail) { microphoneFailed(); }
                })
                .setAudioTrackErrorCallback(new JavaAudioDeviceModule.AudioTrackErrorCallback() {
                    @Override public void onWebRtcAudioTrackInitError(String detail) { playbackFailed(); }
                    @Override public void onWebRtcAudioTrackStartError(
                            JavaAudioDeviceModule.AudioTrackStartErrorCode code, String detail) {
                        playbackFailed();
                    }
                    @Override public void onWebRtcAudioTrackError(String detail) { playbackFailed(); }
                })
                .createAudioDeviceModule();
        try {
            factory = PeerConnectionFactory.builder().setAudioDeviceModule(audio)
                    .setVideoEncoderFactory(new DefaultVideoEncoderFactory(egl.getEglBaseContext(), false, false))
                    .setVideoDecoderFactory(new DefaultVideoDecoderFactory(egl.getEglBaseContext()))
                    .createPeerConnectionFactory();
        } finally {
            audio.release();
        }
    }

    private void microphoneFailed() {
        callback(() -> { if (microphone != null) stopMicrophone(State.MICROPHONE_FAILED); });
    }

    private void playbackFailed() {
        callback(() -> events.state(null, State.PLAYBACK_FAILED));
    }

    private void requireStarted() throws IOException {
        if (room == null || factory == null) throw new IOException("Meeting media not started");
    }

    private void apply(NativeMeetingSignaling.Snapshot next) throws IOException {
        if (!next.self().joined() || room != null && (!room.call.equals(next.call) ||
                !room.chat.equals(next.chat) || !room.selfId.equals(next.selfId))) {
            revoke();
            throw new IOException("Meeting authority changed");
        }
        room = next;
        if (next.iceServers != null) {
            List<PeerConnection.IceServer> supplied = new ArrayList<>();
            for (NativeMeetingSignaling.IceServer server : next.iceServers) {
                PeerConnection.IceServer.Builder value = PeerConnection.IceServer.builder(server.urls);
                if (server.username != null) value.setUsername(server.username);
                if (server.credential != null) value.setPassword(server.credential);
                supplied.add(value.createIceServer());
            }
            ice = supplied;
        }
        if (microphone != null && !permitted(Manifest.permission.RECORD_AUDIO))
            stopMicrophone(State.MICROPHONE_PERMISSION_REQUIRED);
        if (camera != null && !permitted(Manifest.permission.CAMERA))
            stopCamera(State.CAMERA_PERMISSION_REQUIRED);
        Iterator<Map.Entry<String, Peer>> open = peers.entrySet().iterator();
        while (open.hasNext()) {
            Map.Entry<String, Peer> item = open.next();
            NativeMeetingSignaling.Participant participant = next.participants.get(item.getKey());
            if (participant == null || !participant.joined()) {
                open.remove();
                item.getValue().dispose();
                events.state(item.getKey(), State.PEER_LEFT);
            }
        }
        for (NativeMeetingSignaling.Participant member : next.participants.values()) {
            if (!member.joined() || next.selfId.equals(member.id) || peers.containsKey(member.id)) continue;
            Peer peer = new Peer(member.id, next.selfId.compareTo(member.id) < 0);
            peers.put(member.id, peer);
            events.state(peer.id, State.CONNECTING);
            if (peer.offerer) {
                peer.expectAnswer = true;
                peer.createLocal(false, new MediaConstraints());
            }
        }
    }

    private boolean permitted(String permission) {
        return app.checkSelfPermission(permission) == PackageManager.PERMISSION_GRANTED;
    }

    private void stopMicrophone(State state) {
        AudioTrack track = microphone;
        AudioSource source = audioSource;
        microphone = null;
        audioSource = null;
        if (track != null) track.setEnabled(false);
        for (Peer peer : peers.values()) peer.publishTracks();
        if (track != null) track.dispose();
        if (source != null) source.dispose();
        if (state != null) events.state(null, state);
    }

    private void startCamera(String device, int width, int height, int fps) {
        long starting = ++cameraEpoch;
        try {
            CameraEnumerator enumerator = Camera2Enumerator.isSupported(app) ?
                    new Camera2Enumerator(app) : new Camera1Enumerator(true);
            camera = enumerator.createCapturer(device, new CameraVideoCapturer.CameraEventsHandler() {
                @Override public void onCameraError(String description) { cameraFailed(starting); }
                @Override public void onCameraDisconnected() { cameraFailed(starting); }
                @Override public void onCameraFreezed(String description) { cameraFailed(starting); }
                @Override public void onCameraOpening(String name) {}
                @Override public void onCameraClosed() {}
                @Override public void onFirstFrameAvailable() {
                    callback(() -> {
                        if (cameraEpoch == starting && camera != null)
                            events.state(null, State.CAMERA_FRAMES_AVAILABLE);
                    });
                }
            });
            if (camera == null) throw new IllegalStateException("Camera unavailable");
            cameraTexture = SurfaceTextureHelper.create("U1-meeting-camera", egl.getEglBaseContext());
            videoSource = factory.createVideoSource(false);
            camera.initialize(cameraTexture, app, videoSource.getCapturerObserver());
            cameraTrack = factory.createVideoTrack("u1-meeting-camera", videoSource);
            cameraTrack.setEnabled(true);
            for (Peer peer : peers.values()) peer.publishTracks();
            events.state(null, State.CAMERA_STARTING);
            camera.startCapture(width, height, fps);
        } catch (RuntimeException unavailable) {
            stopCamera(State.CAMERA_FAILED);
        }
    }

    private void cameraFailed(long epoch) {
        callback(() -> {
            if (cameraEpoch == epoch && camera != null) stopCamera(State.CAMERA_FAILED);
        });
    }

    private void stopCamera(State state) {
        ++cameraEpoch;
        VideoTrack track = cameraTrack;
        cameraTrack = null;
        if (track != null) track.setEnabled(false);
        for (Peer peer : peers.values()) peer.publishTracks();
        CameraVideoCapturer open = camera;
        camera = null;
        boolean interrupted = false;
        if (open != null) {
            try { open.stopCapture(); }
            catch (InterruptedException stopped) { interrupted = true; }
            finally { open.dispose(); }
        }
        if (track != null) track.dispose();
        if (videoSource != null) { videoSource.dispose(); videoSource = null; }
        if (cameraTexture != null) { cameraTexture.dispose(); cameraTexture = null; }
        if (interrupted) Thread.currentThread().interrupt();
        if (state != null) events.state(null, state);
    }

    private interface Task { void run() throws Exception; }

    private CompletableFuture<Void> submit(Task task) {
        CompletableFuture<Void> result = new CompletableFuture<>();
        try {
            worker.execute(() -> {
                try {
                    if (!authorized()) throw new IOException("Meeting media inactive");
                    task.run();
                    result.complete(null);
                } catch (Exception | LinkageError failure) {
                    result.completeExceptionally(failure);
                }
            });
        } catch (RejectedExecutionException closed) {
            result.completeExceptionally(new IOException("Meeting media inactive"));
        }
        return result;
    }

    private boolean authorized() {
        if (stopped.get()) return false;
        try {
            if (currentAuthorization.getAsBoolean()) return true;
        } catch (RuntimeException unavailable) { /* An unverified room may not keep sending. */ }
        revoke();
        return false;
    }

    private void callback(Task task) {
        if (!stopped.get()) submit(task);
    }

    private void revoke() {
        close(true);
    }

    /** Stop local media. The host separately sends the original scoped leave once. */
    @Override public void close() {
        close(false);
    }

    private void close(boolean revoked) {
        if (!stopped.compareAndSet(false, true)) return;
        worker.execute(() -> {
            try {
                if (revoked) events.state(null, State.AUTHORIZATION_ENDED);
            } finally {
                boolean failed = false;
                for (Peer peer : peers.values()) failed |= !release(peer::dispose);
                peers.clear();
                failed |= !release(() -> stopCamera(null));
                failed |= !release(() -> stopMicrophone(null));
                if (factory != null) { failed |= !release(factory::dispose); factory = null; }
                if (egl != null) { failed |= !release(egl::release); egl = null; }
                room = null;
                ice.clear();
                if (failed) events.state(null, State.MEDIA_UNAVAILABLE);
                events.state(null, State.CLOSED);
            }
        });
        worker.shutdown();
    }

    private static boolean release(Runnable cleanup) {
        try {
            cleanup.run();
            return true;
        } catch (RuntimeException | LinkageError unavailable) {
            return false;
        }
    }

    private final class Peer implements PeerConnection.Observer {
        final String id;
        final boolean offerer;
        final PeerConnection connection;
        final AtomicBoolean live = new AtomicBoolean(true);
        final ArrayDeque<IceCandidate> remoteIce = new ArrayDeque<>();
        final ArrayDeque<IceCandidate> localIce = new ArrayDeque<>();
        final ArrayDeque<SessionDescription> incoming = new ArrayDeque<>();
        final List<VideoTrack> rendered = new ArrayList<>();
        final java.util.concurrent.atomic.AtomicLong rendererEpoch = new java.util.concurrent.atomic.AtomicLong();
        long lastSignal;
        boolean remoteSet, localSent, expectAnswer, settingDescription;
        RtpSender audioSender, videoSender;
        VideoSink sink, boundSink;

        Peer(String id, boolean offerer) throws IOException {
            this.id = id;
            this.offerer = offerer;
            PeerConnection.RTCConfiguration options = new PeerConnection.RTCConfiguration(new ArrayList<>(ice));
            options.sdpSemantics = PeerConnection.SdpSemantics.UNIFIED_PLAN;
            connection = factory.createPeerConnection(options, this);
            if (connection == null) throw new IOException("Native meeting peer unavailable");
            try {
                connection.setAudioRecording(false);
                if (offerer) {
                    RtpTransceiver.RtpTransceiverInit direction = new RtpTransceiver.RtpTransceiverInit(
                            RtpTransceiver.RtpTransceiverDirection.SEND_RECV);
                    connection.addTransceiver(MediaStreamTrack.MediaType.MEDIA_TYPE_AUDIO, direction);
                    connection.addTransceiver(MediaStreamTrack.MediaType.MEDIA_TYPE_VIDEO, direction);
                    refreshSenders();
                }
            } catch (RuntimeException | LinkageError unavailable) {
                release(connection::dispose);
                throw unavailable;
            }
        }

        void afterNative(Task task) {
            callback(() -> {
                if (peers.get(id) != this || !live.get()) return;
                try { task.run(); }
                catch (Exception | LinkageError rejected) { signalFailed(); }
            });
        }

        void refreshSenders() {
            audioSender = null;
            videoSender = null;
            for (RtpTransceiver transceiver : connection.getTransceivers()) {
                if (transceiver.isStopped()) continue;
                if (audioSender == null && transceiver.getMediaType() == MediaStreamTrack.MediaType.MEDIA_TYPE_AUDIO)
                    audioSender = transceiver.getSender();
                if (videoSender == null && transceiver.getMediaType() == MediaStreamTrack.MediaType.MEDIA_TYPE_VIDEO)
                    videoSender = transceiver.getSender();
            }
            publishTracks();
        }

        void publishTracks() {
            boolean audioBound = audioSender != null && audioSender.setTrack(microphone, false);
            if (audioSender != null && !audioBound)
                events.state(id, State.MICROPHONE_FAILED);
            connection.setAudioRecording(microphone != null && audioBound);
            if (videoSender != null && !videoSender.setTrack(cameraTrack, false))
                events.state(id, State.CAMERA_FAILED);
        }

        void refreshRenderer() {
            unbindRenderer();
            if (sink == null) return;
            VideoSink destination = sink;
            long renderer = rendererEpoch.get();
            AtomicBoolean firstFrame = new AtomicBoolean();
            boundSink = frame -> {
                if (!live.get() || renderer != rendererEpoch.get() || !authorized()) return;
                destination.onFrame(frame);
                if (firstFrame.compareAndSet(false, true))
                    afterNative(() -> {
                        if (renderer == rendererEpoch.get())
                            events.state(id, State.REMOTE_VIDEO_FRAMES_AVAILABLE);
                    });
            };
            for (RtpReceiver receiver : connection.getReceivers()) {
                MediaStreamTrack track = receiver.track();
                if (track instanceof VideoTrack) {
                    VideoTrack video = (VideoTrack)track;
                    video.addSink(boundSink);
                    rendered.add(video);
                }
            }
        }

        void unbindRenderer() {
            rendererEpoch.incrementAndGet();
            for (VideoTrack track : rendered) track.removeSink(boundSink);
            rendered.clear();
            boundSink = null;
        }

        void createLocal(boolean answering, MediaConstraints options) {
            settingDescription = true;
            // Announce the description before any local ICE from its generation.
            localSent = false;
            SdpObserver callback = new SdpResult(this) {
                @Override public void onCreateSuccess(SessionDescription description) {
                    afterNative(() -> connection.setLocalDescription(new SdpResult(Peer.this) {
                        @Override public void onSetSuccess() {
                            afterNative(() -> localDescriptionSent(description));
                        }
                    }, description));
                }
            };
            if (answering) connection.createAnswer(callback, options);
            else connection.createOffer(callback, options);
        }

        void localDescriptionSent(SessionDescription description) throws Exception {
            String type = description.type == SessionDescription.Type.OFFER ? "offer" : "answer";
            events.signal(id, new JSONObject().put("description", new JSONObject().put("type", type)
                    .put("sdp", description.description)).toString());
            localSent = true;
            while (!localIce.isEmpty()) sendCandidate(localIce.removeFirst());
            settingDescription = false;
            if (remoteSet) while (!remoteIce.isEmpty()) addRemoteIce(remoteIce.removeFirst());
            drainDescriptions();
        }

        void sendCandidate(IceCandidate value) throws Exception {
            JSONObject candidate = new JSONObject().put("candidate", value.sdp)
                    .put("sdpMid", value.sdpMid == null ? JSONObject.NULL : value.sdpMid)
                    .put("sdpMLineIndex", value.sdpMLineIndex);
            events.signal(id, new JSONObject().put("candidate", candidate).toString());
        }

        void receive(JSONObject envelope) throws Exception {
            if (envelope.has("candidate")) {
                JSONObject candidate = envelope.getJSONObject("candidate");
                String value = candidate.getString("candidate");
                if (value.isEmpty()) return;
                int line = candidate.optInt("sdpMLineIndex", -1);
                String mid = candidate.isNull("sdpMid") ? null : candidate.getString("sdpMid");
                if (line < 0 && mid == null) throw new IOException("Invalid meeting ICE route");
                IceCandidate event = new IceCandidate(mid, line, value);
                if (remoteSet && !settingDescription) addRemoteIce(event);
                else appendIce(remoteIce, event);
                return;
            }
            JSONObject sdp = envelope.getJSONObject("description");
            boolean offer = "offer".equals(sdp.getString("type"));
            if (offer == offerer || !offer && !expectAnswer) {
                events.state(id, State.SIGNAL_REJECTED);
                return;
            }
            if (!offer) expectAnswer = false;
            if (!incoming.isEmpty()) throw new IOException("Meeting SDP already pending");
            incoming.add(new SessionDescription(offer ? SessionDescription.Type.OFFER :
                    SessionDescription.Type.ANSWER, sdp.getString("sdp")));
            drainDescriptions();
        }

        void drainDescriptions() {
            if (settingDescription || incoming.isEmpty()) return;
            SessionDescription description = incoming.removeFirst();
            settingDescription = true;
            remoteSet = false;
            connection.setRemoteDescription(new SdpResult(this) {
                @Override public void onSetSuccess() {
                    afterNative(() -> {
                        remoteSet = true;
                        refreshSenders();
                        refreshRenderer();
                        while (!remoteIce.isEmpty()) addRemoteIce(remoteIce.removeFirst());
                        settingDescription = false;
                        if (description.type == SessionDescription.Type.OFFER) {
                            createLocal(true, new MediaConstraints());
                        } else drainDescriptions();
                    });
                }
            }, description);
        }

        void addRemoteIce(IceCandidate event) {
            connection.addIceCandidate(event, new AddIceObserver() {
                @Override public void onAddSuccess() {}
                @Override public void onAddFailure(String error) {
                    afterNative(() -> events.state(id, State.SIGNAL_REJECTED));
                }
            });
        }

        void signalFailed() {
            settingDescription = false;
            localSent = false;
            expectAnswer = false;
            localIce.clear();
            remoteIce.clear();
            incoming.clear();
            events.state(id, State.SIGNAL_REJECTED);
        }

        @Override public void onIceCandidate(IceCandidate value) {
            // The Java signal object is a value, unlike receiver/transceiver pointers.
            afterNative(() -> {
                if (localSent) sendCandidate(value);
                else appendIce(localIce, value);
            });
        }

        @Override public void onConnectionChange(PeerConnection.PeerConnectionState state) {
            afterNative(() -> {
                if (state == PeerConnection.PeerConnectionState.CONNECTED) events.state(id, State.TRANSPORT_CONNECTED);
                else if (state == PeerConnection.PeerConnectionState.DISCONNECTED) events.state(id, State.RECONNECTING);
                else if (state == PeerConnection.PeerConnectionState.FAILED) events.state(id, State.PEER_FAILED);
            });
        }

        @Override public void onTrack(RtpTransceiver ignored) {
            // Native disposes this argument after the callback. Refresh from the owned peer later.
            afterNative(this::refreshRenderer);
        }

        void dispose() {
            live.set(false);
            try {
                unbindRenderer();
                connection.setAudioRecording(false);
            } finally {
                connection.dispose();
            }
        }

        @Override public void onSignalingChange(PeerConnection.SignalingState state) {}
        @Override public void onIceConnectionChange(PeerConnection.IceConnectionState state) {}
        @Override public void onIceConnectionReceivingChange(boolean receiving) {}
        @Override public void onIceGatheringChange(PeerConnection.IceGatheringState state) {}
        @Override public void onIceCandidatesRemoved(IceCandidate[] candidates) {}
        @Override public void onAddStream(MediaStream stream) {}
        @Override public void onRemoveStream(MediaStream stream) {}
        @Override public void onDataChannel(org.webrtc.DataChannel channel) {}
        @Override public void onRenegotiationNeeded() {}
    }

    private static void appendIce(ArrayDeque<IceCandidate> queue, IceCandidate candidate) throws IOException {
        if (queue.size() >= PENDING_ICE) throw new IOException("Meeting peer ICE arrived before SDP");
        queue.add(candidate);
    }

    private class SdpResult implements SdpObserver {
        private final Peer peer;
        SdpResult(Peer peer) { this.peer = peer; }
        @Override public void onCreateSuccess(SessionDescription description) {}
        @Override public void onSetSuccess() {}
        @Override public void onCreateFailure(String error) { peer.afterNative(peer::signalFailed); }
        @Override public void onSetFailure(String error) { peer.afterNative(peer::signalFailed); }
    }
}
