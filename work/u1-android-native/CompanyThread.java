package com.xuanjun.customer.review;

import java.util.Collections;

// Kept only by the current account's WorkspacePages. No token or connection secret here.
final class CompanyThread {
    private final String account;
    final UnifiedMembership member;
    final String revision;
    final EmployeeRole employee;
    final String businessKey,businessTitle;
    final String discussionRequest=java.util.UUID.randomUUID().toString().replace("-","");
    final ConversationList records=new ConversationList(Collections.emptyList());
    CompanyThread(String account,UnifiedMembership member,String revision){
        this(account,member,revision,null);
    }
    CompanyThread(String account,UnifiedMembership member,String revision,EmployeeRole employee){
        this(account,member,revision,employee,null,null);
    }
    CompanyThread(String account,UnifiedMembership member,String revision,EmployeeRole employee,String key,String title){
        if(account==null||member==null||revision==null||revision.isEmpty())throw new IllegalArgumentException();
        businessKey=key;businessTitle=title;
        if(key!=null)records.active.title=title;
        this.account=account;this.member=member;this.revision=revision;this.employee=employee;
        records.active.customerRevision=revision;
    }
    boolean localSection(){return businessKey!=null&&businessKey.startsWith("section:local-default-v1-");}
    boolean belongs(String current,UnifiedMembership selected){
        return account.equals(current)&&member.sameGrant(selected);
    }
    boolean matches(String current,UnifiedMembership selected,String verifiedProfile){
        return belongs(current,selected)&&revision.equals(verifiedProfile);
    }
    String name(){
        return records.active.title.isEmpty()?"新建私聊":records.active.title;
    }
}
