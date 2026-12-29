package com.xuanjun.enterprise;

import java.util.HashSet;
import java.util.Set;
import org.json.JSONArray;
import org.json.JSONObject;
import org.json.JSONException;

/** Pure display and validation rules. No account identifier or meeting grant is persisted. */
final class EnterpriseEntry {
    private EnterpriseEntry(){}
    static String banner(String company,String slogan){
        String text=slogan.trim();
        return text.isEmpty()?company.trim()+"携手AI\n一起共享未来。":text;
    }
    // The approved source has an opaque white matte. Keep its ink unchanged,
    // discard the matte and measure the bounds from each build's actual bitmap.
    static int[] inkBounds(int[] argb,int width,int height){
        int left=width,right=-1,top=height,bottom=-1;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int i=y*width+x,c=argb[i];
            int least=Math.min((c>>>16)&255,Math.min((c>>>8)&255,c&255));
            if((c>>>24)==0||least>=240){argb[i]=0;continue;}
            left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=y;
        }
        return right<0?null:new int[]{left,top,right+1-left,bottom+1-top};
    }

    static String[] invite(String chat,String request,Set<String> selected,JSONArray available,String current)throws JSONException{
        if(chat.isEmpty()||request.isEmpty()||selected.isEmpty())throw new JSONException("Missing invitation");
        HashSet<String> ids=new HashSet<>();
        JSONArray members=new JSONArray(),experts=new JSONArray();
        for(int i=0;i<available.length();i++){
            JSONObject person=available.getJSONObject(i);
            String id=person.getString("id"),kind=person.getString("kind");
            if(person.isNull("id")||id.trim().isEmpty()||!ids.add(id)||
                    !("member".equals(kind)||"expert".equals(kind)))throw new JSONException("Invalid candidate");
            if(selected.contains(id))("member".equals(kind)?members:experts).put(id);
        }
        if(!ids.containsAll(selected))throw new JSONException("Candidate no longer available");
        String[] args={"chat",chat,"request_id",request,"memberIds",members.toString(),"expertIds",experts.toString()};
        if(current==null)return args;
        String[] adding=java.util.Arrays.copyOf(args,10);adding[8]="call";adding[9]=current;return adding;
    }
    static String verifiedCall(JSONObject reply,String chat,Set<String> requested,String current)throws JSONException{
        String id=reply.getString("call"),self=reply.getString("selfId");
        if(reply.isNull("call")||reply.isNull("selfId")||id.trim().isEmpty()||self.isEmpty()||
                !chat.equals(reply.getString("chat"))||(current!=null&&!current.equals(id))||
                (current==null&&!self.equals(reply.getString("caller"))))throw new JSONException("Wrong call");
        JSONArray people=reply.getJSONArray("participants");
        Set<String> found=new HashSet<>();
        for(int i=0;i<people.length();i++){
            JSONObject p=people.getJSONObject(i);
            String who=p.getString("id");
            if(!found.add(who)||self.equals(who)&&!"joined".equals(p.getString("state")))throw new JSONException("Invalid participant");
        }
        if(!found.remove(self)||!found.containsAll(requested)||(current==null&&!found.equals(requested)))
            throw new JSONException("Wrong participants");
        return id;
    }
}
