package com.xuanjun.customer.review;

import java.io.IOException;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.Set;
import java.util.concurrent.atomic.AtomicBoolean;
import org.json.JSONArray;
import org.json.JSONObject;

/** Worker-thread adapter for the original enterprise call actions. It owns no media or credentials. */
final class NativeMeetingSignaling {
    interface Channel {
        // This must reflect the current signed-in account, enterprise grant and verified room grant.
        Scope currentScope() throws Exception;
        // Use the bound authorization only. This call must never select a different enterprise session.
        JSONObject post(Scope bound, JSONObject body) throws Exception;
    }

    static final class Scope {
        final String account, org, member, grantRevision, chat, roomRevision;

        Scope(String account, String org, String member, String grantRevision,
              String chat, String roomRevision) {
            this.account = scopeValue(account);
            this.org = scopeValue(org);
            this.member = scopeValue(member);
            this.grantRevision = scopeValue(grantRevision);
            this.chat = scopeValue(chat);
            this.roomRevision = scopeValue(roomRevision);
        }

        boolean matches(Scope other) {
            return other != null && account.equals(other.account) && org.equals(other.org) &&
                member.equals(other.member) && grantRevision.equals(other.grantRevision) &&
                chat.equals(other.chat) && roomRevision.equals(other.roomRevision);
        }
    }

    static final class Candidate {
        final String id, name, kind, fullname, nickname, maskedEmail;

        private Candidate(JSONObject value) throws IOException {
            id = required(value, "id");
            name = text(value, "name");
            kind = required(value, "kind");
            if (!("member".equals(kind) || "expert".equals(kind)))
                throw new IOException("Invalid meeting invite kind");
            fullname = text(value, "fullname");
            nickname = text(value, "nickname");
            maskedEmail = text(value, "maskedEmail");
        }
    }

    static final class Participant {
        final String id, name, state;
        final boolean consent, aiConsent;

        private Participant(JSONObject value) throws IOException {
            id = required(value, "id");
            name = text(value, "name");
            state = required(value, "state");
            if (!("ringing".equals(state) || "joined".equals(state) ||
                  "left".equals(state) || "declined".equals(state)))
                throw new IOException("Unknown meeting participation state");
            consent = flag(value, "consent");
            aiConsent = optionalFlag(value, "aiConsent");
            if (aiConsent && !consent) throw new IOException("Invalid meeting consent");
        }

        boolean joined() {
            return "joined".equals(state);
        }
    }

    static final class IceServer {
        final String urls, username, credential;

        private IceServer(JSONObject value) throws IOException {
            urls = required(value, "urls");
            if (urls.length() > 300 ||
                !(urls.startsWith("stun:") || urls.startsWith("turn:") || urls.startsWith("turns:")) ||
                urls.endsWith(":") || urls.chars().anyMatch(c -> Character.isWhitespace(c) ||
                                                            Character.isSpaceChar(c) || Character.isISOControl(c)))
                throw new IOException("Invalid meeting ICE server");
            username = optionalText(value, "username");
            credential = optionalText(value, "credential");
            if ((username != null && username.length() > 512) ||
                (credential != null && credential.length() > 512))
                throw new IOException("Invalid meeting ICE credentials");
        }
    }

    static final class Snapshot {
        final String chat, call, selfId, caller;
        final boolean aiConsentAvailable;
        final Map<String, Participant> participants;
        // null means the server did not advertise ICE configuration in this response.
        final List<IceServer> iceServers;

        private Snapshot(JSONObject value, Scope bound, String expectedCall) throws Exception {
            chat = required(value, "chat");
            call = required(value, "call");
            selfId = required(value, "selfId");
            caller = required(value, "caller");
            if (!bound.chat.equals(chat) || !bound.member.equals(selfId) ||
                (expectedCall != null && !expectedCall.equals(call)))
                throw new IOException("Meeting scope changed");
            aiConsentAvailable = optionalFlag(value, "aiConsentAvailable");
            JSONArray people = value.getJSONArray("participants");
            Map<String, Participant> listed = new LinkedHashMap<>();
            for (int i = 0; i < people.length(); i++) {
                Participant member = new Participant(people.getJSONObject(i));
                if (listed.put(member.id, member) != null)
                    throw new IOException("Duplicate meeting participant");
            }
            if (!listed.containsKey(selfId)) throw new IOException("Missing local meeting participant");
            participants = Collections.unmodifiableMap(listed);
            if (!value.has("iceServers")) {
                iceServers = null;
            } else {
                JSONArray options = value.getJSONArray("iceServers");
                if (!self().joined() || options.length() > 8)
                    throw new IOException("Unexpected ICE configuration");
                List<IceServer> parsed = new ArrayList<>();
                for (int i = 0; i < options.length(); i++) parsed.add(new IceServer(options.getJSONObject(i)));
                iceServers = Collections.unmodifiableList(parsed);
            }
        }

        Participant self() {
            return participants.get(selfId);
        }
    }

    static final class Signal {
        final String source;
        final long index;
        // The authorized peer envelope is preserved. Media uses only description/candidate.
        final String envelope;

        private Signal(String source, long index, String envelope) {
            this.source = source;
            this.index = index;
            this.envelope = envelope;
        }
    }

    static final class Poll {
        final Snapshot snapshot;
        final List<Signal> signals;
        final int ignoredSignals;
        private final long from, through;

        private Poll(Snapshot snapshot, List<Signal> signals, int ignoredSignals, long from, long through) {
            this.snapshot = snapshot;
            this.signals = Collections.unmodifiableList(signals);
            this.ignoredSignals = ignoredSignals;
            this.from = from;
            this.through = through;
        }
    }

    private final Scope bound;
    private final Channel channel;
    private final AtomicBoolean stopped = new AtomicBoolean();
    private Snapshot room;
    private Map<String, Candidate> available = Collections.emptyMap();
    private long cursor;
    private Poll outstanding;
    private boolean leaveSent;
    private String inviteToLeave;

    NativeMeetingSignaling(Scope bound, Channel channel) {
        this.bound = Objects.requireNonNull(bound);
        this.channel = Objects.requireNonNull(channel);
    }

    /** Stops local work immediately. An explicit leave can still use only the same authorized room. */
    void stop() {
        stopped.set(true);
    }

    boolean authorized() {
        try {
            return !stopped.get() && bound.matches(channel.currentScope());
        } catch (Exception unavailable) {
            return false;
        }
    }

    synchronized List<Candidate> candidates() throws Exception {
        JSONObject reply = send(action("call_candidates").put("chat", bound.chat));
        JSONArray items = reply.getJSONArray("items");
        Map<String, Candidate> next = new LinkedHashMap<>();
        for (int i = 0; i < items.length(); i++) {
            Candidate item = new Candidate(items.getJSONObject(i));
            if (bound.member.equals(item.id) || next.put(item.id, item) != null)
                throw new IOException("Invalid meeting candidate");
        }
        available = next;
        return Collections.unmodifiableList(new ArrayList<>(available.values()));
    }

    synchronized JSONArray history() throws Exception {
        JSONArray result = send(action("call_history").put("chat", bound.chat)).getJSONArray("items");
        for (int i = 0; i < result.length(); i++) {
            if (!bound.chat.equals(required(result.getJSONObject(i), "chat")))
                throw new IOException("Meeting history scope changed");
        }
        return result;
    }

    /** Call only from the separate, explicitly confirmed whole-room action. */
    synchronized Snapshot start() throws Exception {
        if (room != null) throw new IOException("Meeting already exists");
        checkScope(false);
        JSONObject reply = channel.post(bound, action("call_start").put("chat", bound.chat));
        checkScope(true);
        if (reply == null) throw new IOException("Missing meeting response");
        Snapshot next = new Snapshot(reply, bound, null);
        if (!next.self().joined() || !next.selfId.equals(next.caller))
            throw new IOException("Meeting start did not match the current participant");
        inviteToLeave = next.call;
        requireRunning();
        room = next;
        return next;
    }

    /** The caller supplies a stable request ID for an explicitly selected invitation. */
    synchronized Snapshot invite(String requestId, Set<String> selected) throws Exception {
        if (requestId == null || !requestId.matches("[A-Za-z0-9_.:-]{1,128}") ||
            selected == null || selected.isEmpty()) throw new IOException("Missing directed invitation");
        if (room != null && (!room.self().joined() || !room.selfId.equals(room.caller)))
            throw new IOException("Local member cannot invite into this call");
        Set<String> targets = new HashSet<>(selected);
        JSONArray members = new JSONArray(), experts = new JSONArray();
        for (String id : targets) {
            Candidate choice = available.get(id);
            if (choice == null || (room != null && room.participants.containsKey(id)))
                throw new IOException("Meeting candidate no longer available");
            ("member".equals(choice.kind) ? members : experts).put(id);
        }
        String expected = room == null ? null : room.call;
        JSONObject body = action("call_invite").put("chat", bound.chat).put("request_id", requestId)
            .put("memberIds", members).put("expertIds", experts);
        if (expected != null) body.put("call", expected);
        checkScope(false);
        JSONObject reply = channel.post(bound, body);
        checkScope(true);
        if (reply == null) throw new IOException("Missing meeting response");
        Snapshot next = new Snapshot(reply, bound, expected);
        Set<String> peers = new HashSet<>(next.participants.keySet());
        peers.remove(next.selfId);
        if (!next.self().joined() || !next.selfId.equals(next.caller) ||
            !peers.containsAll(targets) || (expected == null && !peers.equals(targets)))
            throw new IOException("Directed invitation response did not match selection");
        // A confirmed late invitation is useful only for cleaning up its exact call.
        inviteToLeave = next.call;
        requireRunning();
        room = next;
        return next;
    }

    /** The original account-wide check may surface a different room. Never adopt it here. */
    synchronized Snapshot checkIncoming() throws Exception {
        if (room != null && room.self().joined()) throw new IOException("Meeting already joined");
        JSONObject reply = send(action("call_check"));
        if (reply.length() == 0 || !bound.chat.equals(required(reply, "chat"))) {
            room = null;
            return null;
        }
        Snapshot next = new Snapshot(reply, bound, room == null ? null : room.call);
        if (!"ringing".equals(next.self().state) || (room != null && !room.caller.equals(next.caller)))
            throw new IOException("Meeting is no longer ringing");
        room = next;
        return next;
    }

    synchronized Snapshot join() throws Exception {
        Snapshot original = requireRoom();
        if (!"ringing".equals(original.self().state) && !original.self().joined())
            throw new IOException("Meeting cannot be joined");
        Snapshot next = joined(send(roomAction("call_join", original)), original);
        room = next;
        return next;
    }

    synchronized Snapshot consent(boolean transcription, boolean ai) throws Exception {
        Snapshot original = requireJoined();
        if (ai && (!transcription || !original.aiConsentAvailable))
            throw new IOException("Meeting AI consent is unavailable");
        JSONObject body = roomAction("call_consent", original).put("consent", transcription);
        if (ai || original.aiConsentAvailable) body.put("aiConsent", ai);
        Snapshot next = joined(send(body), original);
        if (next.self().consent != transcription || (!ai && next.self().aiConsent))
            throw new IOException("Meeting consent result did not match");
        room = next;
        return next;
    }

    synchronized Snapshot signal(String target, String envelope) throws Exception {
        Snapshot original = requireJoined();
        Participant peer = original.participants.get(target);
        if (peer == null || !peer.joined() || original.selfId.equals(target))
            throw new IOException("Meeting peer is unavailable");
        checkEnvelope(envelope);
        Snapshot next = joined(send(roomAction("call_signal", original).put("target", target)
                                    .put("signal", envelope)), original);
        room = next;
        return next;
    }

    synchronized Poll poll() throws Exception {
        Snapshot original = requireJoined();
        JSONObject reply = send(roomAction("call_poll", original).put("after", cursor));
        Snapshot next = joined(reply, original);
        JSONArray events = reply.getJSONArray("signals");
        if (events.length() > 16) throw new IOException("Invalid meeting poll batch");
        List<Signal> signals = new ArrayList<>();
        long last = cursor;
        int ignored = 0;
        for (int i = 0; i < events.length(); i++) {
            JSONObject event = events.getJSONObject(i);
            long index = integer(event.opt("index"));
            if (index <= last) throw new IOException("Invalid meeting signal order");
            last = index;
            String source = required(event, "source");
            Participant peer = next.participants.get(source);
            if (peer == null || !peer.joined() || next.selfId.equals(source))
                throw new IOException("Unexpected meeting signal source");
            String envelope = text(event, "signal");
            try {
                checkEnvelope(envelope);
                signals.add(new Signal(source, index, envelope));
            } catch (IOException invalid) {
                ignored++;
            }
        }
        requireRunning();
        room = next;
        outstanding = new Poll(next, signals, ignored, cursor, last);
        return outstanding;
    }

    /** Advance only after the media caller accepted all usable envelopes from this poll. */
    synchronized void acknowledge(Poll batch) throws Exception {
        checkScope(false);
        if (batch == null || batch != outstanding || batch.from != cursor)
            throw new IOException("Stale meeting poll");
        cursor = batch.through;
        outstanding = null;
    }

    /** Explicit leave/decline is one shot and never uses a replacement account grant. */
    void leave() throws Exception {
        stop();
        synchronized (this) {
            String call = room == null ? inviteToLeave : room.call;
            if (leaveSent || call == null) return;
            checkScope(true);
            leaveSent = true;
            channel.post(bound, action("call_leave").put("chat", bound.chat).put("call", call));
        }
    }

    private Snapshot requireRoom() throws IOException {
        if (room == null) throw new IOException("No bound meeting");
        return room;
    }

    private Snapshot requireJoined() throws IOException {
        Snapshot original = requireRoom();
        if (!original.self().joined()) throw new IOException("Meeting not joined");
        return original;
    }

    private Snapshot joined(JSONObject reply, Snapshot original) throws Exception {
        Snapshot next = new Snapshot(reply, bound, original.call);
        if (!next.self().joined() || !original.caller.equals(next.caller))
            throw new IOException("Meeting participation changed");
        return next;
    }

    private JSONObject send(JSONObject request) throws Exception {
        checkScope(false);
        JSONObject reply = channel.post(bound, request);
        checkScope(false);
        if (reply == null) throw new IOException("Missing meeting response");
        return reply;
    }

    private void checkScope(boolean allowLeave) throws Exception {
        if (!allowLeave) requireRunning();
        if (!bound.matches(channel.currentScope())) {
            stop();
            throw new IOException("Meeting authorization changed");
        }
        if (!allowLeave) requireRunning();
    }

    private void requireRunning() throws IOException {
        if (stopped.get()) throw new IOException("Meeting already stopped");
    }

    private static JSONObject action(String op) throws Exception {
        return new JSONObject().put("action", op);
    }

    private JSONObject roomAction(String op, Snapshot original) throws Exception {
        return action(op).put("chat", bound.chat).put("call", original.call);
    }

    private static void checkEnvelope(String data) throws IOException {
        if (data == null || data.length() > 32000) throw new IOException("Invalid meeting signal");
        try {
            org.json.JSONTokener parser = new org.json.JSONTokener(data);
            Object decoded = parser.nextValue();
            if (!(decoded instanceof JSONObject) || parser.nextClean() != 0)
                throw new IOException("Invalid meeting signal envelope");
            JSONObject envelope = (JSONObject)decoded;
            if (envelope.length() != 1) throw new IOException("Invalid meeting signal envelope");
            if (envelope.has("description")) {
                JSONObject description = envelope.getJSONObject("description");
                String type = required(description, "type");
                if (!"offer".equals(type) && !"answer".equals(type))
                    throw new IOException("Invalid meeting SDP type");
                required(description, "sdp");
            } else if (envelope.has("candidate")) {
                JSONObject candidate = envelope.getJSONObject("candidate");
                text(candidate, "candidate");
                optionalText(candidate, "sdpMid");
                optionalText(candidate, "usernameFragment");
                Object line = candidate.opt("sdpMLineIndex");
                if (line != null && line != JSONObject.NULL && integer(line) > Integer.MAX_VALUE)
                    throw new IOException("Invalid meeting ICE line");
            } else {
                throw new IOException("Unknown meeting signal envelope");
            }
        } catch (org.json.JSONException invalid) {
            throw new IOException("Invalid meeting signal envelope");
        }
    }

    private static String scopeValue(String value) {
        if (value == null || value.trim().isEmpty()) throw new IllegalArgumentException("Incomplete meeting scope");
        return value;
    }

    private static String text(JSONObject item, String field) throws IOException {
        Object value = item.opt(field);
        if (!(value instanceof String)) throw new IOException("Invalid meeting text: " + field);
        return (String)value;
    }

    private static String required(JSONObject item, String field) throws IOException {
        String value = text(item, field);
        if (value.trim().isEmpty()) throw new IOException("Missing meeting text: " + field);
        return value;
    }

    private static String optionalText(JSONObject item, String field) throws IOException {
        Object value = item.opt(field);
        if (value == null || value == JSONObject.NULL) return null;
        return text(item, field);
    }

    private static boolean flag(JSONObject item, String field) throws IOException {
        Object value = item.opt(field);
        if (!(value instanceof Boolean)) throw new IOException("Invalid meeting flag: " + field);
        return (Boolean)value;
    }

    private static boolean optionalFlag(JSONObject item, String field) throws IOException {
        return item.has(field) && flag(item, field);
    }

    private static long integer(Object value) throws IOException {
        if (!(value instanceof Integer) && !(value instanceof Long))
            throw new IOException("Invalid meeting cursor");
        long number = ((Number)value).longValue();
        if (number < 0) throw new IOException("Invalid meeting cursor");
        return number;
    }
}
