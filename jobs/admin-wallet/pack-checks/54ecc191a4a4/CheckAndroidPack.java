package com.xuanjun.customer.review;

import org.json.JSONArray;
import org.json.JSONObject;

/** Offline JVM checks for the projected Android pack contract. No transport. */
public final class CheckAndroidPack {
    private static final String A = "qa-owner", B = "qa-neighbor";
    private static final String REF = "11111111111111111111111111111111";
    private static final String ALT = "22222222222222222222222222222222";
    private static final String VERSION = "abcdef0123456789abcdef0123456789";
    private static int checked;

    private interface Attempt { void run() throws Exception; }
    private static void require(boolean valid) {
        if (!valid) throw new AssertionError("pack contract check " + (checked + 1));
        checked++;
    }
    private static void reject(Attempt attempt) throws Exception {
        try { attempt.run(); }
        catch (IllegalArgumentException expected) { checked++; return; }
        throw new AssertionError("invalid operation accepted at " + (checked + 1));
    }
    private static void switched(Attempt attempt) throws Exception {
        try { attempt.run(); }
        catch (SecurityException expected) { checked++; return; }
        throw new AssertionError("account change accepted at " + (checked + 1));
    }

    private static final class Sample {
        final WalletOrder order;
        final String uid, ref;
        final int units;
        final long due, face;

        Sample(String uid, String ref, int units, long unitPrice) throws Exception {
            this.uid = uid;
            this.ref = ref;
            this.units = units;
            due = units * unitPrice;
            face = units * 10000L;
            order = units == 1 ? WalletOrder.pack(uid) : WalletOrder.pack(uid, units);
            JSONObject request = order.prepare();
            require(request.length() == 3 && "prepare".equals(request.getString("op")));
            require(order.requestId.equals(request.getString("request_id")));
            JSONArray items = request.getJSONArray("items");
            require(items.length() == 1 && items.getJSONObject(0).length() == 2);
            require("service-pack".equals(items.getJSONObject(0).getString("key"))
                    && items.getJSONObject(0).getInt("units") == units);
            reject(() -> order.packPay(uid, true));
            JSONObject quote = new JSONObject().put("user_id", uid).put("request_id", order.requestId)
                    .put("reference", ref).put("version", VERSION).put("items", items)
                    .put("currency", "CNY").put("state", "pending").put("grossFen", due)
                    .put("eligibleFen", 0).put("discountFen", 0).put("dueFen", due)
                    .put("benefit", "none").put("availableBenefits", new JSONArray().put("none"));
            reject(() -> order.accept(new JSONObject(quote.toString()).put("user_id", uid.equals(A) ? B : A), "none"));
            order.accept(quote, "none");
            require(order.current().due == due);
        }

        JSONObject receipt(String state) throws Exception {
            return new JSONObject().put("reference", ref).put("version", VERSION).put("units", units)
                    .put("state", state).put("dueFen", due).put("faceFen", face)
                    .put("storedFen", "PAID".equals(state) ? 30000L - due : 30000L);
        }

        void request(WalletOrder.PackCall call, String op) throws Exception {
            JSONObject body = call.body();
            require(op.equals(body.getString("op")) && ref.equals(body.getString("reference"))
                    && VERSION.equals(body.getString("version")));
            if ("pack_pay".equals(op)) {
                require(body.length() == 5 && Boolean.TRUE.equals(body.opt("termsAccepted"))
                        && body.getLong("expectedFen") == due);
            } else {
                require(body.length() == 3);
            }
            reject(() -> call.body());
        }

        WalletOrder.PackReceipt accept(WalletOrder.PackCall call, String state) throws Exception {
            WalletOrder.PackReceipt result = order.acceptPack(uid, call, receipt(state));
            require(result.state.equals(state) && result.units == units && result.dueFen == due
                    && result.faceFen == face && result.reference.equals(ref) && result.version.equals(VERSION));
            return result;
        }
    }

    private static void cycle(int units) throws Exception {
        Sample s = new Sample(A, REF, units, 2000);
        Sample neighbor = new Sample(B, ALT, units, 2000);
        WalletOrder order = s.order;
        reject(() -> order.packPay(A, true));
        switched(() -> order.packPreview(B));
        WalletOrder.PackCall first = order.packPreview(A);
        reject(() -> order.acceptPack(A, first, s.receipt("QUOTED")));
        s.request(first, "pack_preview");
        reject(() -> order.packPay(A, true));
        WalletOrder.PackCall second = neighbor.order.packPreview(B);
        neighbor.request(second, "pack_preview");
        switched(() -> order.acceptPack(B, first, s.receipt("QUOTED")));
        reject(() -> order.acceptPack(A, second, s.receipt("QUOTED")));
        reject(() -> order.acceptPack(A, first, neighbor.receipt("QUOTED")));
        reject(() -> order.acceptPack(A, first, s.receipt("QUOTED").put("version", ALT)));
        reject(() -> order.acceptPack(A, first, s.receipt("QUOTED").put("units", units + 1)));
        reject(() -> order.acceptPack(A, first, s.receipt("QUOTED").put("dueFen", s.due + 1)));
        reject(() -> order.acceptPack(A, first, s.receipt("QUOTED").put("faceFen", JSONObject.NULL)));
        order.acceptPack(A, first, s.receipt("QUOTED").put("storedFen", s.due - 1));
        reject(() -> order.packPay(A, true));
        WalletOrder.PackCall preview = order.packPreview(A);
        s.request(preview, "pack_preview");
        s.accept(preview, "QUOTED");
        reject(() -> s.accept(preview, "QUOTED"));
        reject(() -> order.packPay(A, false));
        switched(() -> order.packPay(B, true));
        WalletOrder.PackCall pay = order.packPay(A, true);
        reject(() -> order.packPay(A, true));
        s.request(pay, "pack_pay");
        reject(() -> order.packPay(A, true));
        switched(() -> order.acceptPack(B, pay, s.receipt("PAID")));
        reject(() -> order.acceptPack(A, pay, s.receipt("PAID").put("dueFen", s.due - 1)));
        reject(() -> order.acceptPack(A, pay, s.receipt("PAID").put("faceFen", s.face + 1)));
        reject(() -> s.accept(pay, "QUOTED"));
        require(s.accept(pay, "PAID").storedFen == 30000L - s.due);
        reject(() -> s.accept(pay, "PAID"));
        switched(() -> order.packRead(B));
        WalletOrder.PackCall read = order.packRead(A);
        s.request(read, "pack_read");
        reject(() -> s.accept(read, "QUOTED"));
        s.accept(read, "PAID");
        reject(() -> order.packPay(A, true));
        WalletOrder.PackCall refund = order.packRead(A);
        s.request(refund, "pack_read");
        require(s.accept(refund, "REFUNDED").storedFen == 30000L);
        WalletOrder.PackCall latest = order.packRead(A);
        s.request(latest, "pack_read");
        reject(() -> s.accept(latest, "PAID"));
        s.accept(latest, "REFUNDED");
        reject(() -> order.packPay(A, true));
        neighbor.accept(second, "QUOTED");
        System.out.println("PASS synthetic pack units=" + units + " scope, confirmation, readback and replay");
    }

    private static void lostResponse() throws Exception {
        Sample s = new Sample(A, REF, 1, 2001);
        WalletOrder.PackCall preview = s.order.packPreview(A);
        s.request(preview, "pack_preview");
        s.accept(preview, "QUOTED");
        WalletOrder.PackCall lost = s.order.packPay(A, true);
        s.request(lost, "pack_pay");
        WalletOrder.PackCall query = s.order.packRead(A);
        s.request(query, "pack_read");
        reject(() -> s.accept(lost, "PAID"));
        reject(() -> s.order.packPay(A, true));
        s.accept(query, "PAID");
        reject(() -> s.order.packPreview(A));
        reject(() -> s.order.packPay(A, true));
    }

    public static void main(String[] args) throws Exception {
        reject(() -> WalletOrder.pack(A, 0));
        reject(() -> WalletOrder.pack(A, -1));
        cycle(1);
        cycle(10);
        lostResponse();
        System.out.println("PASS synthetic Android wallet contract, checks=" + checked);
    }
}
