package com.xuanjun.customer.review;

import java.util.*;

// Activity-scoped display model. Absent values never imply ownership or an available payment method.
final class WorkspaceState {
    final List<String> pastInvites=new ArrayList<>();
    final List<String> projects=new ArrayList<>(), history=new ArrayList<>();
    final Map<String,String> chatProjects=new HashMap<>();
    final List<String[]> tokens=new ArrayList<>(), tasks=new ArrayList<>(), ecvLog=new ArrayList<>();
    final List<String[]> invites=new ArrayList<>(), commissions=new ArrayList<>(), referrals=new ArrayList<>();
    String[] defaultContact,summary,job,usage;
    String[] netAmounts, meetingParticipants;
    String ecv, membership, trialDescription, updateNote, micNote;
    static String installedVersion(android.content.Context context){
        try{
            String name=context.getPackageManager().getPackageInfo(context.getPackageName(),0).versionName;
            if(name!=null&&!name.trim().isEmpty())return name.trim();
        }catch(android.content.pm.PackageManager.NameNotFoundException|RuntimeException unavailable){
            // A remote update and the review catalog cannot identify the installed package.
        }
        return "未获取";
    }
    String[] referralCopy;
    String registration,referral;
    WalletViewData wallet=new WalletViewData();
    WalletPresentation.Examples examples;
    String rewardSuffix="";
    boolean offline;
    String passwordNotice="",analysisNotice="";
}
