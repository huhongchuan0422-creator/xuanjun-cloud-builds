package com.xuanjun.customer.review;

import java.io.IOException;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Objects;
import org.json.JSONArray;
import org.json.JSONObject;

final class MessageInbox {
    interface CompanyRead<T>{
        T read(UnifiedMembership.Session authorized,UnifiedMembership.Enterprise api,
               java.util.function.BooleanSupplier current)throws Exception;
    }
    private MessageInbox(){}

    static final class Link{
        final String chat,org,member,company,role,grantRevision,roomRevision;
        final long seconds;
        Link(JSONObject data)throws Exception{
            chat=required(data,"chat");org=required(data,"org");member=required(data,"member");
            company=required(data,"company");role=required(data,"role");grantRevision=required(data,"grantRevision");
            roomRevision=nullable(data,"roomRevision");
            seconds=number(data.opt("lastMessageAt"));
            if(seconds>Long.MAX_VALUE/1000)throw new IOException("Invalid inbox time");
        }
        long millis(){return seconds*1000;}
        boolean belongs(UnifiedMembership grant){
            return grant!=null&&org.equals(grant.org)&&member.equals(grant.id)&&
                role.equals(grant.role)&&grantRevision.equals(grant.revision);
        }
        boolean sameRoom(Link other){
            return other!=null&&chat.equals(other.chat)&&org.equals(other.org)&&member.equals(other.member);
        }
        boolean sameRecord(Link other){
            return sameRoom(other)&&role.equals(other.role)&&grantRevision.equals(other.grantRevision)&&
                company.equals(other.company)&&Objects.equals(roomRevision,other.roomRevision)&&seconds==other.seconds;
        }
        JSONArray position(){return new JSONArray().put(seconds).put(org).put(member).put(chat);}
    }

    static final class Page{
        final List<Link> items;
        final JSONArray next;
        Page(JSONObject data,JSONArray prior)throws Exception{
            JSONArray rows=data.getJSONArray("items");
            if(rows.length()>100)throw new IOException("Invalid inbox page");
            List<Link> result=new ArrayList<>();
            JSONArray previous=prior;
            for(int i=0;i<rows.length();i++){
                Link link=new Link(rows.getJSONObject(i));
                JSONArray position=link.position();
                if(previous!=null&&compare(previous,position)>=0)throw new IOException("Invalid inbox order");
                result.add(link);previous=position;
            }
            Object cursor=data.get("nextCursor");
            if(cursor==JSONObject.NULL)next=null;
            else{
                if(!(cursor instanceof JSONArray)||result.isEmpty()||compare(previous,(JSONArray)cursor)!=0)
                    throw new IOException("Invalid inbox cursor");
                next=(JSONArray)cursor;
            }
            items=Collections.unmodifiableList(result);
        }
    }

    static final class Message{
        final long seq;
        final boolean own;
        final String author,content;
        Message(JSONObject data)throws Exception{
            seq=number(data.opt("seq"));
            own=flag(data,"own");
            author=required(data,"name");
            Object body=data.get("content");
            if(body!=JSONObject.NULL&&!(body instanceof String))throw new IOException("Invalid room message");
            content=body==JSONObject.NULL?null:(String)body;
        }
    }

    static final class Room{
        final String chat,title,revision;
        final List<Message> messages;
        final boolean more,groupChat;
        final long after;
        Room(JSONObject data,Link link,String expectedRevision,long prior)throws Exception{
            if(!link.chat.equals(required(data,"chat"))||flag(data,"external"))throw new IOException("Wrong room");
            chat=link.chat;
            revision=required(data,"roomRevision");
            if(expectedRevision!=null&&!expectedRevision.equals(revision))throw new IOException("Room authorization changed");
            title=required(data,"title");
            groupChat=Boolean.TRUE.equals(data.opt("groupChat"));
            more=flag(data,"more");
            JSONArray rows=data.getJSONArray("messages");
            if(rows.length()>50||more&&rows.length()==0)throw new IOException("Invalid room page");
            List<Message> result=new ArrayList<>();
            long last=prior;
            for(int i=0;i<rows.length();i++){
                Message message=new Message(rows.getJSONObject(i));
                if(message.seq<=last)throw new IOException("Invalid room order");
                result.add(message);last=message.seq;
            }
            messages=Collections.unmodifiableList(result);after=last;
        }
    }

    static boolean allowsPersonalQuestion(JSONObject directory,Link link,Room room){
        if(directory==null||link==null||room==null||!room.groupChat||!link.chat.equals(room.chat)||
           (link.roomRevision!=null&&!link.roomRevision.equals(room.revision)))return false;
        JSONArray chats=directory.optJSONArray("chats");
        if(chats==null)return false;
        JSONObject matching=null;
        for(int i=0;i<chats.length();i++){
            JSONObject item=chats.optJSONObject(i);
            if(item==null||!link.chat.equals(item.opt("id")))continue;
            if(matching!=null)return false;
            matching=item;
        }
        return matching!=null&&room.revision.equals(matching.opt("roomRevision"))&&
            Boolean.TRUE.equals(matching.opt("groupChat"))&&
            (!matching.has("external")||Boolean.FALSE.equals(matching.opt("external")));
    }

    private static int compare(JSONArray a,JSONArray b)throws Exception{
        if(a.length()!=4||b.length()!=4)throw new IOException("Invalid inbox cursor");
        int time=Long.compare(number(b.opt(0)),number(a.opt(0)));
        if(time!=0)return time;
        for(int i=1;i<4;i++){
            int value=string(a.opt(i)).compareTo(string(b.opt(i)));
            if(value!=0)return value;
        }
        return 0;
    }
    private static long number(Object value)throws IOException{
        if(!(value instanceof Integer)&&!(value instanceof Long))throw new IOException("Invalid numeric field");
        long n=((Number)value).longValue();
        if(n<0)throw new IOException("Invalid numeric field");
        return n;
    }
    private static String string(Object value)throws IOException{
        if(!(value instanceof String)||((String)value).trim().isEmpty())throw new IOException("Invalid text field");
        return (String)value;
    }
    private static String required(JSONObject data,String field)throws IOException{return string(data.opt(field));}
    private static String nullable(JSONObject data,String field)throws Exception{
        Object value=data.get(field);
        return value==JSONObject.NULL?null:string(value);
    }
    private static boolean flag(JSONObject data,String field)throws IOException{
        Object value=data.opt(field);
        if(!(value instanceof Boolean))throw new IOException("Invalid flag");
        return (Boolean)value;
    }
}
