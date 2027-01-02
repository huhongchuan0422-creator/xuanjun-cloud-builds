package com.xuanjun.customer.review;

import java.util.*;

// Local view state only. Each screen instance belongs to one signed-in account.
final class ConversationList {
    static final class Entry {
        String title, draft="", project="", attachment="";
        String chatProject="",chatScope="";
        long revision;
        boolean sending;
        boolean archived,deleted;
        final List<String> messages=new ArrayList<>();
        final Set<String> pending=new LinkedHashSet<>();
        Entry(String title){this.title=title;}
    }
    private final List<Entry> all=new ArrayList<>();
    private final Set<Entry> selected=new LinkedHashSet<>();
    final Map<String,List<String>> files=new HashMap<>();
    final Set<String> invites=new LinkedHashSet<>();
    Entry active=new Entry("");
    boolean managing;
    int filter;

    ConversationList(List<String> titles){
        for(String title:titles)all.add(new Entry(title));
    }
    void start(){active=new Entry("");}
    void enter(Entry item){if(all.contains(item)&&!item.deleted)active=item;}
    void resetSelection(){managing=false;selected.clear();}
    void toggle(){managing=!managing;selected.clear();}
    void select(Entry e,boolean checked){
        if(!managing||!all.contains(e))return;
        if(checked)selected.add(e);else selected.remove(e);
    }
    boolean hasSelection(){return !selected.isEmpty();}
    List<Entry> rows(String project,int mode){
        List<Entry> output=new ArrayList<>();
        for(Entry e:all){
            boolean include=!project.isEmpty()? !e.deleted&&project.equals(e.project):
                    mode==2? e.deleted:!e.deleted&&e.project.isEmpty()&&e.archived==(mode==1);
            if(include)output.add(e);
        }
        return output;
    }
    void change(String action,String project){
        if(!managing||selected.isEmpty())return;
        for(Entry e:selected){
            switch(action){
            case "移入项目":if(project==null||project.isEmpty())return;e.project=project;e.archived=false;break;
            case "移出项目":e.project="";e.archived=false;break;
            case "归档":e.project="";e.archived=true;break;
            case "取消归档":e.archived=false;break;
            case "删除":e.deleted=true;if(e==active)start();break;
            case "恢复":e.deleted=false;break;
            default:throw new IllegalArgumentException(action);
            }
        }
        resetSelection();
    }
    void appendLocal(String value){
        String line=value.trim();
        if(line.isEmpty())return;
        if(active.title.isEmpty()){
            active.title=line.substring(0,line.offsetByCodePoints(0,Math.min(24,line.codePointCount(0,line.length()))));
            all.add(0,active);
        }
        active.messages.add(line);active.draft="";
    }
    void clear(){
        resetSelection();files.clear();invites.clear();all.clear();start();filter=0;
    }
}
