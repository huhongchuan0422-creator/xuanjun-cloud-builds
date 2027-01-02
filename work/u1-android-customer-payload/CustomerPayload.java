package com.xuanjun.customer.review;

import com.xuanjun.customer.review.CustomerTransport.Profile;
import com.xuanjun.customer.review.CustomerTransport.Protocol;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.Base64;
import java.util.Collections;
import java.util.List;
import java.util.Locale;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Selected turns only. No file access, connection lookup or transcript storage. */
public final class CustomerPayload {
    private CustomerPayload() {}

    public static final class Attachment {
        private final String name, mime;
        private final byte[] data;

        /** Use only for the exact snapshot approved by the user. */
        public Attachment(String name, String mime, byte[] approvedBytes) throws IOException {
            if (name == null || name.trim().isEmpty() || name.indexOf('/') >= 0 ||
                    name.indexOf('\\') >= 0 || name.indexOf(':') >= 0 ||
                    name.indexOf('\r') >= 0 || name.indexOf('\n') >= 0 || name.indexOf('\0') >= 0 ||
                    mime == null || approvedBytes == null || approvedBytes.length == 0)
                throw new IOException("Invalid attachment snapshot");
            this.name = name;
            this.mime = mime.toLowerCase(Locale.ROOT);
            this.data = approvedBytes.clone();
        }

        /** Re-read bytes must still match the digest taken at selection. */
        public Attachment(String name, String mime, byte[] reread, byte[] approvedSha256) throws IOException {
            this(name, mime, reread);
            try {
                if (approvedSha256 == null || !MessageDigest.isEqual(approvedSha256,
                        MessageDigest.getInstance("SHA-256").digest(data)))
                    throw new IOException("Attachment changed; select again");
            } catch (NoSuchAlgorithmException unavailable) {
                throw new IOException("Attachment verification unavailable");
            }
        }
    }

    public static boolean stream(Profile profile) throws IOException {
        if (profile == null) throw new IOException("Missing customer profile");
        // Profile validates the original Gemini model path, verb and alt parameter.
        return profile.protocol == Protocol.GEMINI && profile.geminiStream();
    }

    public static byte[] text(Profile profile, Long maxTokens, List<String> history,
                              String question, boolean stream) throws IOException {
        return text(profile, maxTokens, history, question, stream, Collections.emptyList());
    }

    public static byte[] text(Profile profile, Long maxTokens, List<String> history,
                              String question, boolean stream, List<Attachment> files) throws IOException {
        boolean boundStream = stream(profile);
        Protocol protocol = profile.protocol;
        boolean gemini = protocol == Protocol.GEMINI;
        if (gemini && stream != boundStream) throw new IOException("Gemini stream does not match endpoint");
        if (protocol == Protocol.CLAUDE ? maxTokens == null || maxTokens <= 0 : maxTokens != null)
            throw new IOException("Specify a positive max_tokens only for Messages");
        if (history == null || question == null || files == null || (question.isEmpty() && files.isEmpty()))
            throw new IOException("Missing user turn");
        try {
            JSONObject request = new JSONObject();
            if (!gemini) {
                request.put("model", profile.model);
                if (stream) request.put("stream", true);
            }
            if (protocol == Protocol.CLAUDE) request.put("max_tokens", maxTokens.longValue());
            JSONArray turns = new JSONArray();
            boolean user = true;
            for (String text : history) {
                append(turns, gemini, user, text);
                user = !user;
            }
            if (!user) throw new IOException("Incomplete conversation pair");
            if (files.isEmpty()) append(turns, gemini, true, question);
            else {
                JSONArray parts = new JSONArray();
                if (!question.isEmpty()) {
                    JSONObject prompt = new JSONObject().put("text", question);
                    if (!gemini) prompt.put("type", protocol == Protocol.RESPONSES ? "input_text" : "text");
                    parts.put(prompt);
                }
                for (Attachment file : files) parts.put(part(protocol, file));
                turns.put(new JSONObject().put("role", "user").put(gemini ? "parts" : "content", parts));
            }
            request.put(gemini ? "contents" : protocol == Protocol.RESPONSES ? "input" : "messages", turns);
            String json = request.toString();
            if (json == null || !StandardCharsets.UTF_8.newEncoder().canEncode(json))
                throw new IOException("Invalid Unicode in request");
            return json.getBytes(StandardCharsets.UTF_8);
        } catch (JSONException invalid) {
            throw new IOException("Cannot serialize text turns");
        }
    }

    private static JSONObject part(Protocol protocol, Attachment file) throws IOException, JSONException {
        if (file == null) throw new IOException("Missing selected attachment");
        String mime = file.mime;
        boolean gemini = protocol == Protocol.GEMINI;
        boolean responses = protocol == Protocol.RESPONSES;
        // Android document providers can report aliases for the same encoded data.
        if ("image/jpg".equals(mime)) mime = "image/jpeg";
        if ("image/x-png".equals(mime)) mime = "image/png";
        if ("audio/x-wav".equals(mime) || "audio/wave".equals(mime)) mime = "audio/wav";
        if (gemini) {
            if ("audio/x-flac".equals(mime)) mime = "audio/flac";
            if ("audio/x-aiff".equals(mime)) mime = "audio/aiff";
            if ("audio/x-m4a".equals(mime)) mime = "audio/m4a";
            if ("video/quicktime".equals(mime)) mime = "video/mov";
            if ("video/x-msvideo".equals(mime)) mime = "video/avi";
            if ("video/x-ms-wmv".equals(mime)) mime = "video/wmv";
        }
        boolean utf8 = mime.matches("text/[a-z0-9.+_-]+|application/(json|xml|yaml|javascript|x-yaml|x-ndjson|[a-z0-9._+-]+[+](json|xml))");
        boolean image = mime.matches("image/(jpeg|png|webp)") ||
                (gemini ? mime.matches("image/(heic|heif)") : mime.equals("image/gif"));
        boolean document = mime.equals("application/pdf") || (responses && mime.matches(
                "application/(msword|rtf|vnd\\.ms-(excel|powerpoint)|vnd\\.oasis\\.opendocument\\.text|" +
                "vnd\\.openxmlformats-officedocument\\.(wordprocessingml\\.document|presentationml\\.presentation|spreadsheetml\\.sheet))"));
        if (responses) {
            if ("audio/mp3".equals(mime)) mime = "audio/mpeg";
            if ("audio/m4a".equals(mime) || "audio/x-m4a".equals(mime)) mime = "audio/mp4";
        }
        boolean audio = responses ? mime.matches("audio/(wav|mpeg|mp4|webm|ogg|pcm)") :
                protocol == Protocol.CHAT && mime.matches("audio/(wav|mp3|mpeg)");
        boolean media = gemini && mime.matches("audio/(wav|mp3|aiff|aac|ogg|flac|mpeg|m4a|l16|opus|alaw|mulaw|webm)|video/(mp4|mpeg|mov|avi|x-flv|mpg|webm|wmv|3gpp)");
        JSONObject block = new JSONObject();
        if (utf8) {
            String text = StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(file.data)).toString();
            if (gemini) return block.put("text", text);
            if (protocol == Protocol.CLAUDE)
                return block.put("type", "document").put("source", new JSONObject()
                        .put("type", "text").put("media_type", "text/plain").put("data", text));
            if (!responses) return block.put("type", "text").put("text", text);
        } else if (!image && !document && !audio && !media) {
            throw new IOException("Attachment type unsupported by selected protocol");
        }
        String data = Base64.getEncoder().encodeToString(file.data);
        if (gemini) return block.put("inlineData", new JSONObject().put("mimeType", mime).put("data", data));
        if (protocol == Protocol.CLAUDE)
            return block.put("type", image ? "image" : "document").put("source", new JSONObject()
                    .put("type", "base64").put("media_type", mime).put("data", data));
        if (audio && responses) return block.put("type", "input_audio")
                .put("audio_url", "data:" + mime + ";base64," + data);
        if (audio) return block.put("type", "input_audio").put("input_audio", new JSONObject()
                .put("format", mime.equals("audio/wav") ? "wav" : "mp3").put("data", data));
        String url = "data:" + mime + ";base64," + data;
        if (image) return responses ? block.put("type", "input_image").put("image_url", url)
                : block.put("type", "image_url").put("image_url", new JSONObject().put("url", url));
        JSONObject content = new JSONObject().put("filename", file.name).put("file_data", url);
        return responses ? content.put("type", "input_file") : block.put("type", "file").put("file", content);
    }

    private static void append(JSONArray turns, boolean gemini, boolean user, String text)
            throws JSONException, IOException {
        if (text == null) throw new IOException("Missing conversation text");
        JSONObject turn = new JSONObject().put("role", user ? "user" : gemini ? "model" : "assistant");
        if (gemini) turn.put("parts", new JSONArray().put(new JSONObject().put("text", text)));
        else turn.put("content", text);
        turns.put(turn);
    }
}
