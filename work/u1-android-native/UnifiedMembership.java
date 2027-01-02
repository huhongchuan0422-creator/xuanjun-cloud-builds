package com.xuanjun.customer.review;

import com.xuanjun.mobile.CenterApi;
import java.io.IOException;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import org.json.JSONArray;
import org.json.JSONObject;

// Personal session transport belongs exclusively to the Activity. No account supplied by a caller.
final class UnifiedMembership {
    enum PrivateAccess { ALLOWED, DENIED, UNAVAILABLE }
    interface Identity { JSONObject post(JSONObject body) throws Exception; }
    interface Enterprise { JSONObject read(String bearer,String action) throws Exception; }
    interface ApplicationBinding { JSONObject read(String bearer,String subject) throws Exception; }
    static final Enterprise CENTER=(token,action)->CenterApi.post(false,token,action,new String[0]);
    final String id,org,revision,company,name,role;
    final boolean canReadBills,localContent;
    static boolean localSection(JSONObject item,String id){
        return id!=null&&id.matches("local-default-v1-[a-f0-9]{64}")&&id.equals(item.opt("id"))
            &&Boolean.TRUE.equals(item.opt("localOnly"))&&!item.has("chat")&&!item.has("roomRevision")
            &&java.util.Arrays.asList("综合管理","财务管理","采购管理","销售管理").contains(item.opt("title"));
    }

    private static String value(JSONObject item,String field) throws IOException {
        Object v=item.opt(field);
        if(!(v instanceof String)||((String)v).trim().isEmpty())throw new IOException();
        return (String)v;
    }
    private UnifiedMembership(JSONObject item) throws Exception {
        id=value(item,"id");org=value(item,"org");revision=value(item,"grantRevision");
        company=value(item,"company");name=value(item,"name");role=value(item,"role");
        canReadBills=Boolean.TRUE.equals(item.opt("canReadBills"));
        localContent=Boolean.TRUE.equals(item.opt("localContent"));
    }
    static List<UnifiedMembership> list(Identity center) throws Exception {
        JSONArray entries=center.post(new JSONObject().put("action","memberships")).getJSONArray("members");
        ArrayList<UnifiedMembership> result=new ArrayList<>();
        for(int i=0;i<entries.length();i++)result.add(new UnifiedMembership(entries.getJSONObject(i)));
        return Collections.unmodifiableList(result);
    }
    static boolean duplicateName(JSONObject input,java.io.InputStream error){
        if(error==null)return false;
        try(java.io.InputStream stream=error;java.io.ByteArrayOutputStream output=new java.io.ByteArrayOutputStream()){
            byte[] buffer=new byte[4096];int count;
            while((count=stream.read(buffer))!=-1){
                if(output.size()+count>1024*1024)return false;
                output.write(buffer,0,count);
            }
            JSONObject reply=new JSONObject(output.toString("UTF-8"));
            Object request=input.opt("request_id");
            return request instanceof String&&!((String)request).isEmpty()&&request.equals(reply.opt("request_id"))
                &&"COMPANY_EXISTS".equals(reply.opt("code"))&&"not_created".equals(reply.opt("state"));
        }catch(Exception unreadable){return false;}
    }
    static String create(Identity center,String company,String request) throws Exception {
        JSONObject reply=center.post(new JSONObject().put("action","enterprise_create_self")
            .put("company",company).put("request_id",request));
        if(reply==null)throw new IOException("Missing creation response");
        String org=value(reply,"org");
        if(!org.matches("[0-9a-f]{32}"))throw new IOException("Invalid created organization");
        return org;
    }
    static String creationStatus(Identity center,String request) throws Exception {
        JSONObject reply=center.post(new JSONObject().put("action","enterprise_create_self_status")
            .put("request_id",request));
        if(reply==null)throw new IOException("Missing creation status");
        if("not_confirmed".equals(value(reply,"state")))return null;
        String org=value(reply,"org");
        if(!"created".equals(value(reply,"state"))||!org.matches("[0-9a-f]{32}"))
            throw new IOException("Invalid creation status");
        return org;
    }
    static UnifiedMembership createdAdmin(List<UnifiedMembership> members,String org){
        UnifiedMembership match=null;
        for(UnifiedMembership member:members){
            if(!member.org.equals(org))continue;
            if(match!=null||!"admin".equals(member.role))return null;
            match=member;
        }
        return match;
    }
    private void verify(JSONObject result) throws IOException {
        if(!id.equals(result.opt("id"))||!org.equals(result.opt("org"))
            ||!revision.equals(result.opt("grantRevision"))||!role.equals(result.opt("role")))
            throw new IOException("Membership changed");
    }
    boolean sameGrant(UnifiedMembership other){
        return other!=null&&id.equals(other.id)&&org.equals(other.org)&&revision.equals(other.revision)&&role.equals(other.role);
    }
    // Only called on explicit selection. A listing alone never creates an enterprise session.
    Session select(Identity center,Enterprise api) throws Exception {
        JSONObject result=center.post(new JSONObject().put("action","select")
            .put("id",id).put("org",org).put("grantRevision",revision));
        verify(result);
        String bearer=value(result,"token");
        JSONObject me=api.read(bearer,"me");
        verify(me);
        return new Session(new UnifiedMembership(me),bearer);
    }
    static final class Session {
        final UnifiedMembership member;
        private final String bearer;
        private Session(UnifiedMembership member,String bearer){
            this.member=member;this.bearer=bearer;
        }
        boolean privateContent(Enterprise api) throws Exception {
            JSONObject me=api.read(bearer,"me");
            member.verify(me);
            return Boolean.TRUE.equals(me.opt("localContent"));
        }
        boolean employeeContent(EmployeeRole employee,Enterprise api) throws Exception {
            return privateContent(api)&&employee.authorizedBy(api.read(bearer,"employee_directory"));
        }
        boolean personalGroupContent(MessageInbox.Link link,MessageInbox.Room room,Enterprise api,
                                     java.util.function.BooleanSupplier current)throws Exception {
            return link!=null&&room!=null&&link.belongs(member)&&room.groupChat&&link.chat.equals(room.chat)
                &&(link.roomRevision==null||link.roomRevision.equals(room.revision))&&current.getAsBoolean()
                &&privateContent(api)&&current.getAsBoolean()
                &&MessageInbox.allowsPersonalQuestion(api.read(bearer,"chat_list"),link,room)
                &&current.getAsBoolean();
        }
        Session resume(List<UnifiedMembership> available,Enterprise api) throws Exception {
            for(UnifiedMembership fresh:available)if(member.sameGrant(fresh)){
                JSONObject me=api.read(bearer,"me");
                fresh.verify(me);
                return new Session(new UnifiedMembership(me),bearer);
            }
            return null;
        }
        JSONObject openService(String action,Enterprise api,java.util.function.BooleanSupplier current)throws Exception{
            if("enterprise_plan".equals(action)||"services".equals(action)||"bills".equals(action)||action.startsWith("section:")){
                JSONObject me=api.read(bearer,"me");
                member.verify(me);
                if(!current.getAsBoolean())throw new IOException();
                JSONObject result;
                if("services".equals(action)){
                    result=api.read(bearer,action);
                }else if("enterprise_plan".equals(action)){
                    if(!"admin".equals(member.role))throw new IOException();
                    result=api.read(bearer,action);
                }else if("bills".equals(action)){
                    if(!Boolean.TRUE.equals(me.opt("canReadBills")))throw new IOException();
                    java.time.LocalDate end=java.time.LocalDate.now(java.time.ZoneOffset.ofHours(8));
                    String from=end.withDayOfMonth(1).toString(),to=end.toString();
                    result=CenterApi.post(false,bearer,action,new String[]{"from",from,"to",to});
                    result.put("period",from+" — "+to);
                }else{
                    String section=action.substring(8);
                    boolean local=section.matches("local-default-v1-[a-f0-9]{64}");
                    if((!local&&!section.matches("[a-f0-9]{32}"))||!Boolean.TRUE.equals(me.opt("localContent")))
                        throw new IOException();
                    result=CenterApi.post(false,bearer,"section_open",new String[]{"section",section});
                    if(local){
                        if(!localSection(result,section))throw new IOException();
                    }else if(Boolean.TRUE.equals(result.opt("localOnly"))||
                            !value(result,"chat").matches("[a-f0-9]{32}"))throw new IOException();
                    value(result,"title");
                }
                member.verify(api.read(bearer,"me"));
                return result;
            }
            throw new IOException();
        }
        JSONObject read(String action,Enterprise api) throws Exception {
            if(!"employee_directory".equals(action)&&!"chat_list".equals(action)
                &&!"my_applications".equals(action))throw new IOException();
            member.verify(api.read(bearer,"me"));
            return api.read(bearer,action);
        }
        ApplicationWorkspace openApplication(String subject,Enterprise api,ApplicationBinding binding,
                                     java.util.function.BooleanSupplier current)throws Exception{
            if(!ApplicationWorkspace.validSubject(subject)||!current.getAsBoolean())throw new IOException();
            member.verify(api.read(bearer,"me"));
            if(!current.getAsBoolean())throw new IOException();
            ApplicationWorkspace route=new ApplicationWorkspace(binding.read(bearer,subject));
            if(!current.getAsBoolean())throw new IOException();
            member.verify(api.read(bearer,"me"));
            if(!current.getAsBoolean())throw new IOException();
            return route;
        }
        String inviteDiscussion(String request,String email,java.util.function.BooleanSupplier current)throws Exception{
            if(!current.getAsBoolean()||!privateContent(CENTER)||!current.getAsBoolean())throw new IOException();
            // The enterprise endpoint creates a separate room only with a valid first invite.
            JSONObject result=CenterApi.post(false,bearer,"chat_invite_new",
                new String[]{"request_id",request,"email",email,"history","new"});
            if(Boolean.TRUE.equals(result.opt("unavailable")))return "暂不能邀请该账号，请核对注册邮箱。";
            if(!value(result,"chat").matches("[a-f0-9]{32}")||!(result.opt("changed") instanceof Boolean))
                throw new IOException();
            return result.getBoolean("changed")?"已邀请。请在消息中打开企业讨论。":"该账号已在此企业讨论中。";
        }
        MessageInbox.Room openShared(MessageInbox.Link link,String revision,long after,Enterprise api,
                                     java.util.function.BooleanSupplier current) throws Exception {
            if(!link.belongs(member)||after<0)throw new IOException("Invalid room scope");
            if(revision!=null&&link.roomRevision!=null&&!revision.equals(link.roomRevision))
                throw new IOException("Room authorization changed");
            member.verify(api.read(bearer,"me"));
            if(!current.getAsBoolean())throw new IOException("Room request is no longer current");
            JSONObject response=CenterApi.post(false,bearer,"chat_open",
                new String[]{"chat",link.chat,"after",Long.toString(after)});
            if(!current.getAsBoolean())throw new IOException("Room request is no longer current");
            return new MessageInbox.Room(response,link,revision==null?link.roomRevision:revision,after);
        }
        NativeMeetingSignaling.Channel meetingChannel(String account,MessageInbox.Link link,MessageInbox.Room room,
                java.util.function.Supplier<NativeMeetingSignaling.Scope> current)throws IOException{
            if(!link.belongs(member)||room==null||!link.chat.equals(room.chat)||current==null||
               (link.roomRevision!=null&&!link.roomRevision.equals(room.revision)))
                throw new IOException("Invalid meeting scope");
            NativeMeetingSignaling.Scope bound=new NativeMeetingSignaling.Scope(account,member.org,member.id,
                member.revision,link.chat,room.revision);
            return new NativeMeetingSignaling.Channel(){
                public NativeMeetingSignaling.Scope currentScope(){
                    NativeMeetingSignaling.Scope live=current.get();
                    return bound.matches(live)?live:null;
                }
                public JSONObject post(NativeMeetingSignaling.Scope scope,JSONObject body)throws Exception{
                    if(!bound.matches(scope)||!bound.matches(current.get()))
                        throw new IOException("Meeting authorization changed");
                    return CenterApi.meeting(bearer,body);
                }
            };
        }
    }
}
