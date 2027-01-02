// Render only public labels supplied by the active account. The provider reference,
 // CSRF proof and registered backup locations never enter the local library.
    private void coachChoices(String kind){
        if(busy||coachChecking||coachInBackground)return;
        coachSuspendChoices();
        coachCloseChat();
        coachChoiceRoot=root;
        final LinearLayout page=content;
        final int epoch=coachChoiceEpoch;
        final String owner=account,ref=sessionRef;
        final boolean backup=kind.equals("backup");
        final String title=backup?"交付备份":kind.equals("chat")?"AI 对话":"语音转文字";
        page.removeAllViews();feedback.setText("");
        page.addView(workspaceAction("返回设置",false,this::coachPreferences));
        if(!backup){
            LinearLayout switcher=new LinearLayout(this);
            switcher.addView(workspaceAction("AI 对话",kind.equals("chat"),()->coachChoices("chat")),new LinearLayout.LayoutParams(0,dp(48),1));
            switcher.addView(workspaceAction("语音转文字",kind.equals("speech"),()->coachChoices("speech")),new LinearLayout.LayoutParams(0,dp(48),1));
            page.addView(switcher);
        }
        page.addView(label(title,17,true));
        page.addView(label(backup?"仅限本人登记的交付目标。选择目标不会立即生成备份。撤销将停止后续访问，已保存的交件仍保留。":
            "仅列出统一账号已授权的连接。变更会影响下列项目，不会开通新的服务。",14,false));
        final LinearLayout panel=coachChoicePanel=column();
        page.addView(panel);
        if(coachGuest||owner==null||ref==null){
            panel.addView(label("隔离试用无法访问个人配置，请登录统一账号。",14,false));return;
        }
        Button refresh=coachChoiceRefresh=workspaceAction("重新读取",false,()->coachChoices(kind));
        page.addView(refresh);
        class Panel {
            int attempt;
            boolean current(){
                return coachChoiceEpoch==epoch&&coachChoicePanel==panel&&page==content&&owner.equals(account)
                    &&ref.equals(sessionRef)&&!coachInBackground&&!recheckAccount&&!coachChecking&&!isDestroyed();
            }
            void confirm(JSONObject row,String id,String name){
                if(!current())return;
                panel.removeAllViews();
                String question=id!=null?"确认选择「"+name+"」？":backup?"确认撤销交付备份授权？":"确认恢复各项目原有连接？";
                panel.addView(label(question,16,true));
                scope(row);
                Button yes=workspaceAction("确认变更",true,()->{
                    if(!current())return;
                    try{
                        JSONObject change=new JSONObject().put("choice",id==null?JSONObject.NULL:id)
                            .put("stamp",row.getString("stamp")).put("confirmed",true);
                        load(change);
                    }catch(JSONException bad){failure("invalid");}
                });
                panel.addView(yes);
                panel.addView(workspaceAction("取消",false,()->{if(current())render(row,false);}));
            }
            void scope(JSONObject row){
                JSONArray projects=row.optJSONArray("projects");
                if(projects==null)return;
                StringBuilder names=new StringBuilder();
                for(int i=0;i<projects.length();i++){
                    if(i>0)names.append("、");
                    names.append(projects.optString(i,"授权项目"));
                }
                panel.addView(label("适用项目 · "+names,13,false));
            }
            void failure(String reason){
                panel.removeAllViews();refresh.setEnabled(true);
                String text;
                if(reason.equals("changed"))text="配置或授权已变化，请重新读取后核对。";
                else if(reason.equals("denied"))text="当前登录或授权已失效，已隐藏选项。";
                else if(reason.equals("unavailable"))text=backup?"当前账号没有可管理的交付备份目标。":"当前项目未提供此项连接。";
                else text="未能核实配置状态，请重新读取。";
                panel.addView(label(text,14,false));
            }
            void render(JSONObject row,boolean saved){
                if(row==null||!kind.equals(row.optString("capability"))){failure("invalid");return;}
                JSONArray choices=row.optJSONArray("choices");
                if(choices==null||choices.length()>100){failure("invalid");return;}
                String selected=row.optString("selected","");
                String selectedName=null;
                panel.removeAllViews();
                for(int i=0;i<choices.length();i++){
                    JSONObject option=choices.optJSONObject(i);
                    if(option==null||option.optString("label","").trim().isEmpty()||!option.optString("id","").matches("[a-f0-9]{64}")){
                        failure("invalid");return;
                    }
                    if(option.optString("id").equals(selected))selectedName=option.optString("label");
                }
                boolean override=row.optBoolean("overridden",false);
                if(saved)panel.addView(label("变更已保存并重新核对",14,true));
                panel.addView(label(selectedName!=null?"当前选择 · "+selectedName:override?"原选择当前不可用":backup?"未选择备份目标":"当前使用项目原配置",14,true));
                if(!backup)panel.addView(label("当前项目已配置 "+row.optInt("configured",0)+" / "+row.optInt("required",0)+" 项",14,false));
                scope(row);
                if(choices.length()==0)panel.addView(label(backup?"暂无已登记的目标。":"暂无其他已授权连接。",14,false));
                for(int i=0;i<choices.length();i++){
                    JSONObject option=choices.optJSONObject(i);
                    String id=option.optString("id"),name=option.optString("label");
                    Button select=workspaceAction(name,false,()->confirm(row,id,name));
                    select.setEnabled(!id.equals(selected));panel.addView(select);
                }
                if(override)panel.addView(workspaceAction(backup?"撤销备份授权":"恢复原配置",false,()->confirm(row,null,"")));
                refresh.setEnabled(true);
            }
            void load(JSONObject change){
                if(!current()||coachCenterTab!=null)return;
                int request=++attempt;
                panel.removeAllViews();refresh.setEnabled(false);
                panel.addView(label(change==null?"正在读取本人配置…":"正在保存并核对…",14,false));
                try{
                    JSONObject body=new JSONObject().put("kind","preferences").put("capability",kind);
                    if(change!=null)body.put("change",change);
                    coachEcoExchange(owner,body,r->{
                        if(request!=attempt||!current())return;
                        if(!"ok".equals(r.optString("state")))failure(r.optString("state"));
                        else render(r.optJSONObject("result"),change!=null);
                    });
                }catch(JSONException bad){failure("invalid");}
            }
        }
        new Panel().load(null);
    }