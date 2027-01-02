package com.xuanjun.customer.review;

import java.util.*;

// Activity-scoped display model. Absent values never imply ownership or an available payment method.
final class WorkspaceState {
    final List<String> pastInvites=new ArrayList<>();
    final List<String> projects=new ArrayList<>(), history=new ArrayList<>();
    final List<String[]> tokens=new ArrayList<>(), tasks=new ArrayList<>(), ecvLog=new ArrayList<>();
    final List<String[]> invites=new ArrayList<>(), commissions=new ArrayList<>(), referrals=new ArrayList<>();
    String[] defaultContact,summary,job,usage;
    String[] netAmounts, meetingParticipants;
    String ecv, membership, trialDescription, release, updateNote, micNote;
    String[] referralCopy;
    String registration,referral;
    WalletViewData wallet=new WalletViewData();
    WalletPresentation.Examples examples;
    String rewardSuffix="";
    boolean offline;
}
