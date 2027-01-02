        private UnifiedMembership.Session companySession;
        private boolean companyVisible;
        private String companyIssue="";
        public String companyAccessIssue(){return companyIssue;}
        public void changeAccountPassword(String current,String next,java.util.function.Consumer<String> failure){
            if(frozen()||!started||proof==null||!pages.active("change-password")){
                failure.accept("当前登录状态无法核对，未提交。");return;
            }
            final WorkspacePages source=pages;
            RequestScope scope=new RequestScope();
            busy=true;
            network.submit(()->{
                boolean changed=false,expired=false,rejected=false;
                try{
                    if(!scope.current()||!started)return;
                    JSONObject reply=http(scope,"change_password",new JSONObject()
                        .put("current_password",current).put("new_password",next));
                    changed=Boolean.TRUE.equals(reply.opt("changed"));
                    if(changed&&scope.current()){
                        NativeSessionStore.clear(NativeWorkspaceActivity.this);
                        forgetChangedLogin(scope.member);
                    }
                }catch(AccessDenied denied){
                    rejected=true;expired=scope.current()&&sessionRejected(scope,denied);
                }catch(Exception unavailable){/* No automatic retry of a password change. */}
                final boolean saved=changed,signedOut=expired,denied=rejected;
                runOnUiThread(()->{
                    if(!scope.live()||source!=pages)return;
                    busy=false;
                    if(saved||signedOut){
                        login();
                        ui.text(feedback,saved?"密码已更新，请重新登录。":"登录已失效，请重新登录。");
                    }else failure.accept(denied?"请核对当前密码后重试。":"密码修改结果未确认，请先核对登录状态。");
                });
            });
        }
        private volatile int choice;
        public String personalAccount(){return account;}
        public void appearanceQuote(String kind,List<String> targets,java.util.function.Consumer<Boolean> complete){
            final RequestScope scope=new RequestScope();
            final WorkspacePages view=pages;
            if(!started||view==null||scope.member==null||scope.csrf==null){complete.accept(false);return;}
            // Quote identifiers only. Never upload a local image or place an order from a preview.
            final List<String> chosen=new java.util.ArrayList<>(targets);
            network.submit(()->{
                if(!scope.current()||!started)return;
                boolean ok=false;
                try{
                    boolean nav="hide-navigation".equals(kind);
                    if(nav?chosen.isEmpty():!chosen.isEmpty()||!("app-color".equals(kind)||"app-icon".equals(kind)))
                        throw new IOException();
                    org.json.JSONArray changes=new org.json.JSONArray();
                    if(nav)for(String target:chosen)changes.put(new JSONObject().put("kind",kind).put("target",target));
                    else changes.put(new JSONObject().put("kind",kind));
                    JSONObject quote=http(scope,"personalization_quote",new JSONObject().put("changes",changes));
                    org.json.JSONArray lines=quote.getJSONArray("lines");
                    if(!"CNY".equals(quote.opt("currency"))||lines.length()!=changes.length()||
                       !Integer.toString(990*changes.length()).equals(quote.getString("totalFen")))throw new IOException();
                    for(int i=0;i<lines.length();i++){
                        JSONObject line=lines.getJSONObject(i);
                        if(!kind.equals(line.opt("kind"))||!"990".equals(line.getString("amountFen"))||
                           (nav?!chosen.get(i).equals(line.opt("target")):line.has("target")))throw new IOException();
                    }
                    ok=true;
                }catch(Exception unavailable){/* No verified quote. Leave the selection untouched. */}
                final boolean verified=ok;
                runOnUiThread(()->{if(started&&scope.live()&&pages==view)complete.accept(verified);});
            });
        }
        public void appColorOrder(String color,String reference,String version,boolean pay,
                                  java.util.function.Consumer<JSONObject> complete){
            final RequestScope scope=new RequestScope();
            final WorkspacePages view=pages;
            if(!started||view==null||scope.member==null||scope.csrf==null||
               !("light-gray".equals(color)||"light-green".equals(color)||"light-purple".equals(color))){
                complete.accept(null);return;
            }
            network.submit(()->{
                if(!scope.current()||!started)return;
                JSONObject verified=null;
                try{
                    JSONObject body=new JSONObject();
                    boolean prepare=reference==null;
                    if(prepare){
                        if(pay||version!=null)throw new IOException();
                        JSONObject settings=http(scope,"wallet_order",new JSONObject().put("op","appearance_state"));
                        if(!scope.member.equals(settings.opt("user_id"))||settings.getLong("settingsVersion")<0||
                           !scope.current()||!started)throw new IOException();
                        body.put("op","appearance_prepare").put("kind","app-color").put("color",color)
                            .put("settingsVersion",settings.getLong("settingsVersion"))
                            .put("request_id",java.util.UUID.randomUUID().toString().replace("-",""));
                    }else{
                        if(!reference.matches("[a-f0-9]{32}")||version==null||!version.matches("[a-f0-9]{32}"))
                            throw new IOException();
                        body.put("op",pay?"appearance_pay":"appearance_read").put("reference",reference).put("version",version);
                        if(pay)body.put("expectedFen",990);
                    }
                    JSONObject order=http(scope,"wallet_order",body);
                    org.json.JSONArray lines=order.getJSONArray("lines");
                    if(!scope.member.equals(order.opt("user_id"))||!"CNY".equals(order.opt("currency"))||
                       !"990".equals(order.getString("dueFen"))||lines.length()!=1||
                       !"app-color".equals(lines.getJSONObject(0).opt("kind"))||
                       !color.equals(lines.getJSONObject(0).opt("color"))||
                       !"990".equals(lines.getJSONObject(0).getString("amountFen"))||
                       !order.getString("reference").matches("[a-f0-9]{32}")||
                       !order.getString("version").matches("[a-f0-9]{32}")||
                       (!prepare&&(!reference.equals(order.opt("reference"))||!version.equals(order.opt("version"))))||
                       !("QUOTED".equals(order.opt("state"))||"PAID".equals(order.opt("state"))))throw new IOException();
                    verified=order;
                }catch(Exception unavailable){/* A failed payment response never authorizes a second debit. */}
                final JSONObject result=verified;
                runOnUiThread(()->{if(started&&scope.live()&&pages==view)complete.accept(result);});
            });
        }
        public void readAppColors(java.util.function.Consumer<java.util.Set<String>> loaded,Runnable unavailable){
            RequestScope scope=new RequestScope();
            WorkspacePages view=pages;
            if(view==null||scope.member==null||scope.csrf==null||!started){unavailable.run();return;}
            network.submit(()->{
                if(!scope.current()||!started)return;
                try{
                    JSONObject reply=http(scope,"wallet_order",new JSONObject().put("op","appearance_state"));
                    if(!scope.member.equals(reply.opt("user_id"))||reply.getLong("settingsVersion")<0)
                        throw new IOException();
                    org.json.JSONArray assets=reply.getJSONArray("assets");
                    java.util.Set<String> purchased=null;
                    for(int i=0;i<assets.length();i++){
                        JSONObject asset=assets.getJSONObject(i);
                        if(!"app-color".equals(asset.opt("kind")))continue;
                        if(purchased!=null)throw new IOException();
                        purchased=new java.util.HashSet<>();
                        org.json.JSONArray history=asset.getJSONArray("history");
                        for(int j=0;j<history.length();j++){
                            JSONObject item=history.getJSONObject(j);
                            if(!(item.opt("reference") instanceof String)||item.getString("reference").trim().isEmpty())
                                throw new IOException();
                            purchased.add(item.getString("color"));
                        }
                    }
                    if(purchased==null)throw new IOException();
                    java.util.Set<String> result=purchased;
                    runOnUiThread(()->{if(scope.live()&&started&&pages==view)loaded.accept(result);});
                }catch(Exception failure){
                    runOnUiThread(()->{if(scope.live()&&started&&pages==view)unavailable.run();});
                }
            });
        }
        public UiLanguage uiLanguage(){return ui;}
        public void personalProState(java.util.function.Consumer<JSONObject> loaded,Runnable unavailable){
            RequestScope scope=new RequestScope();
            WorkspacePages view=pages;
            java.util.function.BooleanSupplier current=()->scope.live()&&started&&view!=null&&pages==view&&view.active("chat");
            if(frozen()||scope.member==null||scope.csrf==null||!current.getAsBoolean()){unavailable.run();return;}
            network.submit(()->{
                JSONObject data=null;
                try{
                    if(!current.getAsBoolean())return;
                    JSONObject state=http(scope,"personal_pro",new JSONObject().put("op","state"));
                    if(scope.member.equals(state.opt("user_id"))&&state.optJSONArray("grants")!=null&&
                        state.optJSONArray("models")!=null&&state.optJSONArray("offers")!=null)data=state;
                }catch(Exception unavailableState){/* The read did not dispatch a model or change any grant. */}
                JSONObject result=data;
                runOnUiThread(()->{
                    if(!current.getAsBoolean())return;
                    if(result==null)unavailable.run();else loaded.accept(result);
                });
            });
        }
        public java.util.function.BooleanSupplier currentChat(){
            RequestScope scope=new RequestScope();
            return ()->started&&scope.member!=null&&scope.csrf!=null&&scope.current();
        }
        public void readPersonalDiscussions(String room,long after,java.util.function.BooleanSupplier visible,
                                            java.util.function.Consumer<JSONObject> loaded,Runnable unavailable){
            RequestScope scope=new RequestScope();
            java.util.function.BooleanSupplier current=()->started&&scope.live()&&visible.getAsBoolean();
            if(frozen()||scope.member==null||scope.csrf==null||!current.getAsBoolean()){unavailable.run();return;}
            network.submit(()->{
                JSONObject data=null;
                try{
                    if(!started||!scope.current())return;
                    JSONObject request=new JSONObject().put("action",room==null?"chat_list":"chat_open");
                    if(room!=null)request.put("chat",room).put("after",after);
                    data=http(scope,"received_discussions",request);
                }catch(Exception ignored){}
                JSONObject result=data;
                runOnUiThread(()->{
                    if(!current.getAsBoolean())return;
                    if(result==null)unavailable.run();else loaded.accept(result);
                });
            });
        }
        public void sharePersonalDiscussion(String room,String text,String requestId,java.util.function.BooleanSupplier visible,
                                            Runnable acknowledged,Runnable unavailable){
            RequestScope scope=new RequestScope();
            java.util.function.BooleanSupplier current=()->started&&scope.live()&&visible.getAsBoolean();
            if(frozen()||scope.member==null||scope.csrf==null||!current.getAsBoolean()){unavailable.run();return;}
            network.submit(()->{
                boolean accepted=false;
                try{
                    if(!started||!scope.current())return;
                    JSONObject response=http(scope,"received_discussions",new JSONObject().put("action","chat_share")
                        .put("chat",room).put("content",text).put("request_id",requestId));
                    accepted=response.opt("seq") instanceof Number&&response.getLong("seq")>0;
                }catch(Exception ignored){}
                boolean delivered=accepted;
                runOnUiThread(()->{
                    if(!current.getAsBoolean())return;
                    if(delivered)acknowledged.run();else unavailable.run();
                });
            });
        }
        public void inviteCompanyDiscussion(UnifiedMembership member,String request,String email,
                java.util.function.BooleanSupplier open,java.util.function.Consumer<String> complete){
            final UnifiedMembership.Session selected=companySession;
            final int attempt=choice;
            final java.util.function.BooleanSupplier account=currentChat();
            java.util.function.BooleanSupplier current=()->attempt==choice&&account.getAsBoolean()&&open.getAsBoolean();
            if(frozen()||selected==null||!member.sameGrant(selectedCompany())||!current.getAsBoolean()){
                complete.accept("请重新核对企业身份。");return;
            }
            network.submit(()->{
                String result;
                try{result=selected.inviteDiscussion(request,email,current);}
                catch(Exception unavailable){result="邀请结果未确认，请先在消息中核对企业讨论。";}
                final String message=result;
                runOnUiThread(()->{if(current.getAsBoolean())complete.accept(message);});
            });
        }
        public void invitePersonalDiscussion(String localId,String email,java.util.function.BooleanSupplier visible,
                                             java.util.function.Consumer<String> complete){
            RequestScope scope=new RequestScope();
            java.util.function.BooleanSupplier current=()->started&&scope.live()&&visible.getAsBoolean();
            if(frozen()||scope.member==null||scope.csrf==null||!current.getAsBoolean())return;
            network.submit(()->{
                String status="邀请结果未确认，请核对注册邮箱后重试。";
                try{
                    if(!started||!scope.current())return;
                    JSONObject result=http(scope,"received_discussions",new JSONObject()
                        .put("action","personal_invite").put("local_chat",localId).put("title","受邀讨论").put("email",email));
                    if(Boolean.TRUE.equals(result.opt("unavailable")))status="暂不能邀请该账号，请核对注册邮箱。";
                    else if(result.optString("chat").matches("[a-f0-9]{32}")&&result.opt("changed") instanceof Boolean)
                        status=result.getBoolean("changed")?"邀请已提交。":"此账号已获邀。";
                }catch(Exception ignored){}
                String message=status;
                runOnUiThread(()->{if(current.getAsBoolean())complete.accept(message);});
            });
        }
        public java.util.function.Supplier<UnifiedMembership.PrivateAccess> privateAuthority(UnifiedMembership member,EmployeeRole employee,CompanyThread topic){
            final UnifiedMembership.Session selected=companySession;
            final int attempt=choice;
            final java.util.function.BooleanSupplier current=currentChat();
            return ()->{
                if(selected==null||!selected.member.sameGrant(member)||!current.getAsBoolean()||choice!=attempt)
                    return UnifiedMembership.PrivateAccess.DENIED;
                try{
                    boolean allowed;
                    if(topic!=null&&topic.localSection()){
                        if(!topic.belongs(personalAccount(),selected.member))return UnifiedMembership.PrivateAccess.DENIED;
                        JSONObject opened=selected.openService(topic.businessKey,UnifiedMembership.CENTER,
                            ()->current.getAsBoolean()&&choice==attempt&&companySession==selected);
                        allowed=topic.businessTitle.equals(opened.opt("title"));
                    }else allowed=employee==null?selected.privateContent(UnifiedMembership.CENTER):
                        selected.employeeContent(employee,UnifiedMembership.CENTER);
                    return allowed&&current.getAsBoolean()&&choice==attempt?
                        UnifiedMembership.PrivateAccess.ALLOWED:UnifiedMembership.PrivateAccess.DENIED;
                }catch(java.net.SocketTimeoutException|java.net.UnknownHostException|java.net.SocketException|
                       javax.net.ssl.SSLException|java.io.EOFException unavailable){
                    return UnifiedMembership.PrivateAccess.UNAVAILABLE;
                }catch(Exception denied){return UnifiedMembership.PrivateAccess.DENIED;}
            };
        }
        private String navigationKey(){
            try{
                byte[] hash=java.security.MessageDigest.getInstance("SHA-256").digest(account.getBytes(StandardCharsets.UTF_8));
                return android.util.Base64.encodeToString(hash,android.util.Base64.NO_WRAP);
            }catch(java.security.NoSuchAlgorithmException missing){throw new IllegalStateException(missing);}
        }
        public String previousCompany(){
            return account==null?null:getSharedPreferences("u1-navigation",MODE_PRIVATE).getString(navigationKey(),null);
        }
        public void rememberCompany(String org){
            if(account==null||java.util.Objects.equals(previousCompany(),org))return;
            getSharedPreferences("u1-navigation",MODE_PRIVATE).edit().putString(navigationKey(),org).apply();
        }
        public UnifiedMembership selectedCompany(){
            return companyVisible&&companySession!=null?companySession.member:null;
        }
        public void suspendCompany(){choice++;companyVisible=false;}
        public void releaseCompany(){suspendCompany();companySession=null;}
        public void createEnterprise(String company,String request,
                java.util.function.BooleanSupplier visible,java.util.function.Consumer<String> created,Runnable duplicate,Runnable unavailable){
            RequestScope scope=new RequestScope();
            java.util.function.BooleanSupplier current=()->started&&scope.live()&&visible.getAsBoolean();
            companyIssue="";
            if(frozen()||scope.member==null||scope.csrf==null||!current.getAsBoolean()){
                companyIssue="未能核对当前登录身份，本次请求未发送。";unavailable.run();return;
            }
            network.submit(()->{
                try{
                    if(!started||!scope.current())return;
                    UnifiedMembership.Identity center=body->http(scope,"enterprise_identity",body);
                    final String org=company==null?UnifiedMembership.creationStatus(center,request):
                        UnifiedMembership.create(center,company,request);
                    runOnUiThread(()->{
                        if(!current.getAsBoolean())return;
                        companyIssue=org==null?"尚未查到本次创建记录。":"";
                        created.accept(org);
                    });
                }catch(Exception error){
                    boolean expired=error instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)error);
                    runOnUiThread(()->{
                        if(!current.getAsBoolean())return;
                        if(expired){login();return;}
                        String action=company==null?"核对创建结果":"创建企业";
                        if(error instanceof EnterpriseIdentityResponse){
                            EnterpriseIdentityResponse response=(EnterpriseIdentityResponse)error;
                            if(company!=null&&response.duplicate){duplicate.run();return;}
                            int status=response.status;
                            if(status==404||status==405)companyIssue=action+"的服务入口暂不可用（HTTP "+status+"）。";
                            else if(status==409)companyIssue="企业创建结果未确认（HTTP 409）。";
                            else if(status==429)companyIssue="请求过于频繁，请稍后核对。";
                            else companyIssue=action+"请求未获确认（HTTP "+status+"）。";
                        }else if(error instanceof AccessDenied)
                            companyIssue=action+"请求被拒绝（HTTP "+((AccessDenied)error).status+"）。";
                        else if(error instanceof java.net.SocketTimeoutException)
                            companyIssue=action+"超时，请核对原请求。";
                        else if(error instanceof java.net.UnknownHostException||error instanceof java.net.ConnectException||
                                error instanceof javax.net.ssl.SSLException)
                            companyIssue="未能连接企业服务，请检查网络。";
                        else if(error instanceof org.json.JSONException)
                            companyIssue="无法读取企业服务返回的结果。";
                        else companyIssue="暂时无法确认创建结果。";
                        unavailable.run();
                    });
                }
            });
        }
        public void companyInvitations(String action,String id,String org,
                                       java.util.function.Consumer<JSONObject> result,Runnable unavailable){
            WorkspacePages view=pages;
            if(frozen()||!started||view==null||!(view.active("company")||view.active("home"))){unavailable.run();return;}
            String invitationPage=view.active("company")?"company":"home";
            boolean listing="invitations".equals(action);
            if(listing?(id!=null||org!=null):
                !(("accept_invitation".equals(action)||"decline_invitation".equals(action))&&
                  id!=null&&!id.isEmpty()&&org!=null&&!org.isEmpty()))throw new IllegalArgumentException();
            RequestScope scope=new RequestScope();
            if(scope.member==null||scope.csrf==null){unavailable.run();return;}
            int requestChoice=choice;
            java.util.function.BooleanSupplier live=()->scope.live()&&started&&requestChoice==choice&&
                pages==view&&view.active(invitationPage);
            network.submit(()->{
                try{
                    if(!scope.current()||!started||requestChoice!=choice)return;
                    JSONObject request=new JSONObject().put("action",action);
                    if(!listing)request.put("id",id).put("org",org);
                    JSONObject response=http(scope,"enterprise_identity",request);
                    runOnUiThread(()->{if(live.getAsBoolean())result.accept(response);});
                }catch(Exception error){
                    boolean expired=error instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)error);
                    runOnUiThread(()->{
                        if(!live.getAsBoolean())return;
                        if(expired)login();else unavailable.run();
                    });
                }
            });
        }
        public void personalBenefits(java.util.function.Consumer<JSONObject> loaded){
            if(frozen())return;
            WorkspaceState owner=display;
            request(scope->{
                JSONObject result=http(scope,"benefits",null);
                if(scope.member==null||!scope.member.equals(result.opt("user_id")))throw new SecurityException();
                return result.getJSONObject("benefits");
            },data->{
                if(display==owner&&pages!=null&&pages.active("my-benefits"))loaded.accept(data);
            },"暂时无法读取权益。");
        }
        public void messageMemberships(java.util.function.Consumer<List<UnifiedMembership>> loaded,Runnable unavailable){
            if(frozen()||!started||proof==null||!pages.active("messages"))return;
            RequestScope scope=new RequestScope();
            network.submit(()->{
                try{
                    if(!started||!scope.current())return;
                    List<UnifiedMembership> result=UnifiedMembership.list(body->http(scope,"enterprise_identity",body));
                    runOnUiThread(()->{
                        if(started&&scope.live()&&pages!=null&&pages.active("messages"))loaded.accept(result);
                    });
                }catch(Exception error){
                    boolean expired=error instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)error);
                    runOnUiThread(()->{
                        if(!started||!scope.live()||pages==null||!pages.active("messages"))return;
                        if(expired)login();else unavailable.run();
                    });
                }
            });
        }
        public void messageInbox(org.json.JSONArray cursor,java.util.function.Consumer<MessageInbox.Page> loaded,Runnable unavailable){
            if(frozen()||!started||proof==null||!pages.active("messages"))return;
            RequestScope scope=new RequestScope();
            network.submit(()->{
                try{
                    if(!started||!scope.current())return;
                    JSONObject request=new JSONObject().put("action","inbox");
                    if(cursor!=null)request.put("cursor",cursor);
                    MessageInbox.Page result=new MessageInbox.Page(http(scope,"enterprise_identity",request),cursor);
                    runOnUiThread(()->{
                        if(started&&scope.live()&&pages!=null&&pages.active("messages"))loaded.accept(result);
                    });
                }catch(Exception error){
                    boolean expired=error instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)error);
                    runOnUiThread(()->{
                        if(!started||!scope.live()||pages==null||!pages.active("messages"))return;
                        if(expired)login();else unavailable.run();
                    });
                }
            });
        }
        public void selectMessageCompany(UnifiedMembership picked,Runnable loaded,Runnable unavailable){
            messageCompany(picked,true,(authorized,api,current)->null,ignored->loaded.run(),unavailable);
        }
        public void openMessageRoom(UnifiedMembership picked,MessageInbox.Link link,String revision,long after,
                                    java.util.function.Consumer<MessageInbox.Room> loaded,Runnable unavailable){
            if(!link.belongs(picked)){unavailable.run();return;}
            messageCompany(picked,false,(authorized,api,current)->authorized.openShared(link,revision,after,api,current),loaded,unavailable);
        }
        public java.util.function.BooleanSupplier personalGroupAuthority(MessageInbox.Link link,MessageInbox.Room room){
            UnifiedMembership.Session selected=companySession;
            java.util.function.BooleanSupplier current=currentChat();
            return ()->{
                if(selected==null||!current.getAsBoolean())return false;
                try{return selected.personalGroupContent(link,room,UnifiedMembership.CENTER,current);}
                catch(Exception unavailable){return false;}
            };
        }
        public NativeMeetingSignaling meetingRoom(MessageInbox.Link link,MessageInbox.Room room)throws IOException{
            if(frozen()||!started||proof==null||companySession==null||room==null||!room.groupChat)
                throw new IOException("需要已核对的共享群聊");
            RequestScope accountScope=new RequestScope();
            int requestChoice=choice;
            UnifiedMembership.Session selected=companySession;
            NativeMeetingSignaling.Scope bound=new NativeMeetingSignaling.Scope(accountScope.member,selected.member.org,
                selected.member.id,selected.member.revision,link.chat,room.revision);
            return new NativeMeetingSignaling(bound,selected.meetingChannel(accountScope.member,link,room,
                ()->started&&accountScope.current()&&requestChoice==choice?bound:null));
        }
        private <T> void messageCompany(UnifiedMembership picked,boolean visible,MessageInbox.CompanyRead<T> read,
                                          java.util.function.Consumer<T> loaded,Runnable unavailable){
            WorkspacePages view=pages;
            if(frozen()||!started||view==null||!view.active("messages")){unavailable.run();return;}
            RequestScope scope=new RequestScope();
            if(scope.member==null||scope.csrf==null){unavailable.run();return;}
            int attempt=++choice;
            UnifiedMembership.Session existing=companySession;
            java.util.function.BooleanSupplier current=()->started&&scope.current()&&attempt==choice&&
                pages==view&&view.active("messages");
            UnifiedMembership.Enterprise enterprise=(token,action)->{
                if(!current.getAsBoolean())throw new IOException();
                return UnifiedMembership.CENTER.read(token,action);
            };
            java.util.function.BooleanSupplier live=()->scope.live()&&current.getAsBoolean();
            network.submit(()->{
                try{
                    if(!current.getAsBoolean())return;
                    UnifiedMembership.Identity center=body->http(scope,"enterprise_identity",body);
                    UnifiedMembership.Session authorized=existing!=null&&existing.member.sameGrant(picked)?
                        existing.resume(java.util.Collections.singletonList(picked),enterprise):picked.select(center,enterprise);
                    if(authorized==null)throw new IOException();
                    T result=read.read(authorized,enterprise,current);
                    runOnUiThread(()->{
                        if(!live.getAsBoolean())return;
                        companySession=authorized;companyVisible=visible;
                        loaded.accept(result);
                    });
                }catch(Exception error){
                    boolean expired=error instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)error);
                    runOnUiThread(()->{
                        if(!live.getAsBoolean())return;
                        if(expired)login();else unavailable.run();
                    });
                }
            });
        }
        public void openApplication(UnifiedMembership member,String subject,
                java.util.function.Consumer<ApplicationWorkspace> loaded,Runnable unavailable){
            UnifiedMembership.Session selected=companySession;
            if(frozen()||!started||proof==null||selected==null||member!=selectedCompany()||
                !pages.active("company")||!ApplicationWorkspace.validSubject(subject))return;
            RequestScope scope=new RequestScope();
            int attempt=++choice;
            java.util.function.BooleanSupplier current=()->started&&scope.current()&&attempt==choice;
            java.util.function.BooleanSupplier visible=()->scope.live()&&current.getAsBoolean()&&
                selected==companySession&&member==selectedCompany()&&pages!=null&&pages.active("company");
            network.submit(()->{
                try{
                    ApplicationWorkspace route=selected.openApplication(subject,UnifiedMembership.CENTER,
                        (bearer,app)->com.xuanjun.mobile.CenterApi.post(false,bearer,"service_application_mount",
                            new String[]{"subject",app}),current);
                    runOnUiThread(()->{if(visible.getAsBoolean())loaded.accept(route);});
                }catch(Exception error){
                    runOnUiThread(()->{if(visible.getAsBoolean())unavailable.run();});
                }
            });
        }
        public java.util.List<String> readIpImage(android.graphics.Bitmap image){
            try{
                Class<?> type=Class.forName("com.xuanjun.mobile.DeviceOcr");
                Object reader=type.getConstructor(android.content.res.AssetManager.class).newInstance(getAssets());
                try{
                    Object lines=type.getMethod("read",android.graphics.Bitmap.class).invoke(reader,image);
                    java.util.List<String> result=new java.util.ArrayList<>();
                    if(lines instanceof Iterable<?>)for(Object line:(Iterable<?>)lines)if(line instanceof String)result.add((String)line);
                    return result;
                }finally{((AutoCloseable)reader).close();}
            }catch(Exception|LinkageError unavailable){return null;}
        }
        public void registerIp(UnifiedMembership member,com.xuanjun.enterprise.IpOrderBridge.Registration application,
                               java.util.function.Consumer<String> done){
            UnifiedMembership.Session selected=companySession;
            if(selected==null||member!=selectedCompany()||frozen()){done.accept(null);return;}
            RequestScope scope=new RequestScope();int attempt=choice;
            java.util.function.BooleanSupplier current=()->scope.current()&&started&&choice==attempt
                &&companySession==selected&&!Thread.currentThread().isInterrupted();
            network.submit(()->{
                String outcome=null;
                try{outcome=selected.registerIp(application,current);}
                catch(Exception unknown){/* Never retry registration from this callback. */}
                String result=outcome;
                runOnUiThread(()->{if(current.getAsBoolean()&&member==selectedCompany())done.accept(result);});
            });
        }
        public void transferIpFile(UnifiedMembership member,JSONObject order,JSONObject entry,JSONObject original,
                              String kind,android.net.Uri uri,String digest,java.util.function.Consumer<String> done){
            UnifiedMembership.Session selected=companySession;
            if(selected==null||member!=selectedCompany()||frozen()){done.accept(null);return;}
            RequestScope scope=new RequestScope();int attempt=choice;
            java.util.function.BooleanSupplier current=()->scope.current()&&started&&choice==attempt
                &&companySession==selected&&!Thread.currentThread().isInterrupted();
            network.submit(()->{
                String value=null;
                try{value=selected.transferIpFile(order,entry,original,kind,uri,digest,getContentResolver(),current);}
                catch(Exception failure){/* Unknown outcome must not trigger automatic resubmission. */}
                String result=value;
                runOnUiThread(()->done.accept(current.getAsBoolean()&&member==selectedCompany()?result:null));
            });
        }
        public void saveIpDelivery(UnifiedMembership member,JSONObject order,JSONObject entry,String receipt,
                                   android.net.Uri uri,java.util.function.Consumer<Boolean> done){
            UnifiedMembership.Session selected=companySession;
            if(selected==null||member!=selectedCompany()||frozen()){done.accept(false);return;}
            RequestScope scope=new RequestScope();int attempt=choice;
            java.util.function.BooleanSupplier current=()->scope.current()&&started&&choice==attempt
                &&companySession==selected&&!Thread.currentThread().isInterrupted();
            network.submit(()->{
                try{
                    selected.saveIpDelivery(order,entry,receipt,uri,getContentResolver(),current);
                    runOnUiThread(()->done.accept(current.getAsBoolean()&&member==selectedCompany()));
                }catch(Exception unavailable){runOnUiThread(()->done.accept(false));}
            });
        }
        public void readIpCase(UnifiedMembership member,String service,String ref,String id,java.util.function.Consumer<JSONObject> done){
            UnifiedMembership.Session selected=companySession;
            if(selected==null||member!=selectedCompany()||frozen()){done.accept(null);return;}
            RequestScope scope=new RequestScope();int attempt=choice;
            java.util.function.BooleanSupplier current=()->scope.current()&&started&&choice==attempt&&companySession==selected;
            network.submit(()->{
                JSONObject result=null;
                try{result=selected.readIpCase(service,ref,id,UnifiedMembership.CENTER,current);}
                catch(Exception unavailable){/* Existing order remains unchanged. */}
                JSONObject reply=result;
                runOnUiThread(()->done.accept(current.getAsBoolean()&&member==selectedCompany()&&pages!=null&&pages.active("company")?reply:null));
            });
        }
        public void lookupIp(UnifiedMembership member,String ref,String query,java.util.function.Consumer<String> done){
            UnifiedMembership.Session selected=companySession;
            if(selected==null||member!=selectedCompany()||frozen()){done.accept(null);return;}
            RequestScope scope=new RequestScope();int attempt=choice;
            java.util.function.BooleanSupplier current=()->scope.current()&&started&&choice==attempt&&companySession==selected;
            network.submit(()->{
                String value=null;
                try{value=selected.lookupIp(ref,query,UnifiedMembership.CENTER,current);}catch(Exception unavailable){}
                String reply=value;
                runOnUiThread(()->done.accept(current.getAsBoolean()&&member==selectedCompany()&&pages!=null&&pages.active("company")?reply:null));
            });
        }
        public void enterprise(final String action,UnifiedMembership picked,
                               java.util.function.Consumer<List<UnifiedMembership>> list,
                               java.util.function.Consumer<JSONObject> rows,Runnable unavailable){
            // A chat can read its own drawer. Selection, billing and service actions stay on the enterprise page.
            boolean directory=action.equals("drawer_sections")||action.equals("drawer_applications");
            if(frozen()||pages==null||!(pages.active("company")||directory&&pages.active("company-chat")))return;
            if(directory&&selectedCompany()==null)return;
            if(!started||proof==null){
                releaseCompany();
                companyIssue="无法核对当前账号会话，请重新登录后读取企业授权。";
                unavailable.run();
                return;
            }
            companyIssue="";
            RequestScope scope=new RequestScope();
            // A read-only catalogue shares the current identity generation with the home page.
            int attempt=action.equals("services")||directory?choice:++choice;
            if(action.equals("memberships")||action.equals("select")){companySession=null;companyVisible=false;}
            UnifiedMembership.Session selected=companySession;
            UnifiedMembership.Identity center=body->http(scope,"enterprise_identity",body);
            UnifiedMembership.Enterprise enterprise=(token,op)->{
                if(!scope.current()||!started||attempt!=choice)throw new IOException();
                return UnifiedMembership.CENTER.read(token,op);
            };
            java.util.function.BooleanSupplier live=()->scope.live()&&started&&attempt==choice
                &&pages!=null&&(pages.active("company")||directory&&pages.active("company-chat"))
                &&(!directory||selected==companySession&&companyVisible);
            network.submit(()->{
                try{
                    if(!scope.current()||!started||attempt!=choice)return;
                    if(action.equals("memberships")||action.equals("resume")){
                        List<UnifiedMembership> available=UnifiedMembership.list(center);
                        UnifiedMembership.Session restored=null;
                        if(selected!=null){
                            try{restored=selected.resume(available,enterprise);}
                            catch(Exception error){restored=null;}
                        }
                        final UnifiedMembership.Session resumed=restored;
                        final boolean needsManualSelection=selected!=null&&resumed==null;
                        runOnUiThread(()->{
                            if(!live.getAsBoolean())return;
                            companySession=resumed;companyVisible=resumed!=null;
                            if(needsManualSelection)
                                companyIssue="已读取企业列表，但未能恢复上次身份。请选择企业重新核对。";
                            if(companyVisible)pages.companyHome();else list.accept(available);
                        });
                    }else if(action.equals("select")){
                        UnifiedMembership.Session authorized=picked.select(center,enterprise);
                        runOnUiThread(()->{
                            if(!live.getAsBoolean())return;
                            companySession=authorized;companyVisible=true;
                            rememberCompany(authorized.member.org);
                            pages.open("company");
                        });
                    }else{
                        if(selected==null)throw new IOException();
                        JSONObject result=action.startsWith("section:")||action.equals("bills")||action.equals("enterprise_plan")||action.equals("services")
                            ?selected.openService(action,enterprise,live)
                            :selected.read(action.equals("company_sections")||action.equals("drawer_sections")?"chat_list":
                                action.equals("drawer_applications")?"my_applications":action,enterprise);
                        runOnUiThread(()->{if(live.getAsBoolean()&&companySession==selected)rows.accept(result);});
                    }
                }catch(Exception e){
                    boolean expired=e instanceof AccessDenied&&scope.current()&&sessionRejected(scope,(AccessDenied)e);
                    runOnUiThread(()->{
                        if(!live.getAsBoolean())return;
                        if(!expired&&companySession==selected&&!(e instanceof com.xuanjun.mobile.CenterApi.AccessDenied)
                                &&(action.equals("company_sections")||action.equals("services")||directory||action.startsWith("section:")||
                                   action.equals("enterprise_plan")||action.equals("bills"))){
                            unavailable.run();return;
                        }
                        releaseCompany();
                        if(expired)login();else{
                            if(e instanceof EnterpriseIdentityResponse){
                                int status=((EnterpriseIdentityResponse)e).status;
                                if(status==404||status==405)
                                    companyIssue="企业授权入口暂不可用（HTTP "+status+"）。";
                                else if(status==409)
                                    companyIssue="企业授权状态已变化，请重新读取后选择企业（HTTP 409）。";
                                else companyIssue="企业授权读取失败（HTTP "+status+"）。";
                            }else if(e instanceof java.net.SocketTimeoutException)
                                companyIssue="读取企业授权超时。";
                            else if(e instanceof java.net.UnknownHostException||e instanceof java.net.ConnectException||
                                    e instanceof javax.net.ssl.SSLException)
                                companyIssue="暂时无法连接企业授权服务，请检查网络。";
                            else if(e instanceof AccessDenied)
                                companyIssue="企业授权请求被拒绝（HTTP "+((AccessDenied)e).status+"）。可重新读取。";
                            else if(e instanceof com.xuanjun.mobile.CenterApi.AccessDenied)
                                companyIssue="当前企业身份校验未通过，请重新读取企业授权后选择。";
                            else if(e instanceof org.json.JSONException)
                                companyIssue="企业授权服务返回的数据无法读取。";
                            unavailable.run();
                        }
                    });
                }
            });
        }
