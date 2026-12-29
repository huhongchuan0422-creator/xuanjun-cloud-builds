package com.xuanjun.customer.review;

import java.util.ArrayDeque;

// Screen visits are scoped to this workspace. No credentials, intents or form values are retained.
final class WorkspaceVisits {
    private final ArrayDeque<String> trail=new ArrayDeque<>();
    void reset(){trail.clear();}
    void visit(String source,String destination,boolean replace){
        if(source==null||source.equals(destination)||replace)return;
        trail.addLast(source);
    }
    String previous(String fallback){return trail.isEmpty()?fallback:trail.removeLast();}
}