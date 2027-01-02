package com.xuanjun.customer.review;

import android.content.ClipData;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.provider.OpenableColumns;
import android.webkit.MimeTypeMap;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.function.BooleanSupplier;

/** In-memory references for one draft. Only the host may bind them to a user and conversation. */
public final class CustomerFiles {
    private CustomerFiles() {}

    public static Intent intent() {
        return new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                .setType("*/*").putExtra(Intent.EXTRA_ALLOW_MULTIPLE, true)
                .putExtra(Intent.EXTRA_LOCAL_ONLY, true).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
    }

    public static final class Item {
        public final String name, mime, label;
        public final long size;
        private final Uri uri;
        private final byte[] digest;
        private final byte[] localFrame;

        private Item(Uri uri, String name, String mime, long size, byte[] digest, String label) {
            this(uri,name,mime,size,digest,label,null);
        }

        private Item(Uri uri,String name,String mime,long size,byte[] digest,String label,byte[] localFrame) {
            this.localFrame=localFrame;
            this.uri = uri;
            this.name = name;
            this.mime = mime;
            this.size = size;
            this.digest = digest;
            this.label = label;
        }

        public CustomerPayload.Attachment confirmed(Context context) throws IOException {
            return confirm(context.getContentResolver(), this, () -> true);
        }

        void updateDigest(MessageDigest destination) {
            destination.update(digest);
        }
        boolean isChatFrame(){return localFrame!=null;}
    }

    /** Keep exactly the approved viewport in this draft, without a file or shared URI. */
    public static Item chatFrame(byte[] png) throws IOException {
        if(png==null||png.length==0)throw reselect();
        byte[] frame=png.clone();
        try{
            String name="当前对话画面.png";
            return new Item(null,name,"image/png",frame.length,
                    MessageDigest.getInstance("SHA-256").digest(frame),name,frame);
        }catch(NoSuchAlgorithmException unavailable){throw new IOException(unavailable);}
    }

    private static IOException reselect() {
        return new IOException("附件已变更或无法读取，请重新选择。");
    }

    private static void check(BooleanSupplier current) throws InterruptedIOException {
        if (Thread.currentThread().isInterrupted() || !current.getAsBoolean())
            throw new InterruptedIOException("已取消附件读取。");
    }

    // Accept only documents delivered by the matching system picker result. Never derive a path.
    private static Uri selected(Uri uri) throws IOException {
        if (uri == null || !"content".equals(uri.getScheme()) ||
                uri.getAuthority() == null || uri.getAuthority().isEmpty()) throw reselect();
        return uri;
    }

    private static String name(ContentResolver resolver, Uri uri) throws IOException {
        try (Cursor row = resolver.query(uri, new String[]{OpenableColumns.DISPLAY_NAME}, null, null, null)) {
            if (row == null || !row.moveToFirst()) throw reselect();
            String name = row.getString(row.getColumnIndexOrThrow(OpenableColumns.DISPLAY_NAME));
            if (name == null || name.trim().isEmpty() || name.matches("(?s).*[\\\\/:\\p{Cc}\\p{Zl}\\p{Zp}\\u202a-\\u202e\\u2066-\\u2069].*"))
                throw reselect();
            return name;
        }
    }

    private static String mime(ContentResolver resolver, Uri uri, String name) throws IOException {
        String type = resolver.getType(uri);
        if (type != null) type = type.split(";", 2)[0].trim().toLowerCase(Locale.ROOT);
        if (type == null || type.isEmpty() || type.equals("application/octet-stream")) {
            int dot = name.lastIndexOf('.');
            if (dot < 0 || dot == name.length() - 1) throw reselect();
            String extension = name.substring(dot + 1).toLowerCase(Locale.ROOT);
            type = MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension);
            if (type == null && (extension.equals("md") || extension.equals("markdown"))) type = "text/markdown";
        }
        if (type == null || !type.matches("[a-z0-9.+_-]+/[a-z0-9.+_-]+")) throw reselect();
        return type;
    }

    /** Use this overload after adding a second selection to an existing draft. */
    public static String label(List<Item> files, int index) {
        String name = files.get(index).name;
        int count = 0, order = 0;
        for (int i = 0; i < files.size(); i++) {
            if (name.equalsIgnoreCase(files.get(i).name)) {
                count++;
                if (i == index) order = count;
            }
        }
        return count > 1 ? name + "（" + order + "/" + count + "）" : name;
    }

    public static List<Item> read(Context context, Intent result) throws IOException {
        return read(context, result, () -> true);
    }

    /** Worker thread only. The host checks RESULT_OK and the pending picker scope first. */
    public static List<Item> read(Context context, Intent result, BooleanSupplier current) throws IOException {
        check(current);
        if (result == null) return Collections.emptyList();
        ContentResolver resolver = context.getContentResolver();
        List<Item> files = new ArrayList<>();
        try {
            LinkedHashSet<Uri> selection = new LinkedHashSet<>();
            ClipData clip = result.getClipData();
            if (clip != null && clip.getItemCount() > 0) {
                for (int i = 0; i < clip.getItemCount(); i++) selection.add(selected(clip.getItemAt(i).getUri()));
            } else if (result.getData() != null) {
                selection.add(selected(result.getData()));
            }
            byte[] buffer = new byte[32768];
            try {
                MessageDigest hash = MessageDigest.getInstance("SHA-256");
                for (Uri uri : selection) {
                    check(current);
                    String filename = name(resolver, uri);
                    String type = mime(resolver, uri, filename);
                    long size = 0;
                    check(current);
                    try (InputStream input = resolver.openInputStream(uri)) {
                        if (input == null) throw reselect();
                        while (true) {
                            check(current);
                            int n = input.read(buffer);
                            if (n == -1) break;
                            if (n == 0 || (size += n) > Integer.MAX_VALUE) throw reselect();
                            hash.update(buffer, 0, n);
                        }
                    }
                    if (size == 0) throw reselect();
                    files.add(new Item(uri, filename, type, size, hash.digest(), filename));
                }
            } finally {
                Arrays.fill(buffer, (byte) 0);
            }
        } catch (NoSuchAlgorithmException | IOException | RuntimeException failure) {
            check(current);
            throw reselect();
        }
        check(current);
        for (int i = 0; i < files.size(); i++) {
            Item item = files.get(i);
            String label = label(files, i);
            if (!item.name.equals(label))
                files.set(i, new Item(item.uri, item.name, item.mime, item.size, item.digest, label));
        }
        return Collections.unmodifiableList(files);
    }

    private static CustomerPayload.Attachment confirm(ContentResolver resolver, Item item, BooleanSupplier current)
            throws IOException {
        check(current);
        if(item.localFrame!=null)
            return new CustomerPayload.Attachment(item.name,item.mime,item.localFrame,item.digest);
        try {
            requireSameMetadata(resolver, item, current);
            check(current);
            try (InputStream input = resolver.openInputStream(item.uri)) {
                if (input == null) throw reselect();
                byte[] bytes = new byte[(int) item.size];
                try {
                    for (int at = 0; at < bytes.length; ) {
                        check(current);
                        int n = input.read(bytes, at, bytes.length - at);
                        if (n <= 0) throw reselect();
                        at += n;
                    }
                    if (input.read() != -1) throw reselect();
                    requireSameMetadata(resolver, item, current);
                    check(current);
                    // Attachment clones and verifies these exact bytes, then encodes that clone.
                    return new CustomerPayload.Attachment(item.name, item.mime, bytes, item.digest);
                } finally {
                    Arrays.fill(bytes, (byte) 0);
                }
            }
        } catch (IOException | RuntimeException failure) {
            check(current);
            throw reselect();
        }
    }

    private static void requireSameMetadata(ContentResolver resolver, Item item, BooleanSupplier current)
            throws IOException {
        check(current);
        if (!item.name.equals(name(resolver, item.uri)) || !item.mime.equals(mime(resolver, item.uri, item.name)))
            throw reselect();
    }

    /** Return all approved byte snapshots together or none. No provider is contacted here. */
    public static List<CustomerPayload.Attachment> confirmed(Context context, List<Item> selected,
                                                             BooleanSupplier current) throws IOException {
        check(current);
        ContentResolver resolver = context.getContentResolver();
        List<CustomerPayload.Attachment> batch = new ArrayList<>(selected.size());
        for (Item item : selected) batch.add(confirm(resolver, item, current));
        check(current);
        return Collections.unmodifiableList(batch);
    }
}
