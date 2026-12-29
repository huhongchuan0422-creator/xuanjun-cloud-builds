package com.xuanjun.customer.review;

// Read-only presentation fields. No checkout, account or balance state is changed here.
final class WalletViewData {
    String[] stored={"—","—"}, income={"—","—"}, pack={"—","—"};
    String[][] movements={},coupons={};
    // A ledger entry alone does not establish a payment method, order amount or payment status.
    WalletPresentation.Order completedOrder;
    String available="—",granted="—",used="—",expired="—",rate="",example="",hundredTotal="—";
    String freeCoupon,invitedCoupons;
    String unitPrice="—",unitCredit="—",limit="—",selection="—";
}
