    private GoalSheet currentGoalSheet;
    // The command itself never becomes chat history. Keep each task with its original topic.
    private boolean openGoalCommand(EditText field,ConversationList.Entry entry,CustomerSettings.Selection selection,
            java.util.function.BooleanSupplier visible,TextView notice){
        String original=field.getText().toString();
        java.util.regex.Matcher command=java.util.regex.Pattern.compile(
            "^[\\s\\p{Z}]*([/／][^\\s\\p{Z}]*)(?:(?:\\r\\n|[\\s\\p{Z}])([\\s\\S]*))?\\z").matcher(original);
        if(!command.matches())return false;
        String token=java.text.Normalizer.normalize(command.group(1),java.text.Normalizer.Form.NFKC)
            .toLowerCase(java.util.Locale.ROOT);
        String args=command.group(2)==null?"":command.group(2);
        if(!isLocalTaskCommand(original)){
            if(token.equals("/")&&args.isEmpty()){
                notice.setText("/goal 或 /g 新建目标，/swarm 创建蜂群。单独输入命令可查看本话题任务。");return true;
            }
            if(!token.matches("/[a-z]+"))return false;
            notice.setText("未识别的命令，未发送。可用 /goal、/g、/swarm。");return true;
        }
        if(host.frozen()||entry.sending||!visible.getAsBoolean()||!field.isAttachedToWindow())return true;
        String reference=token.contains("#")?token.substring(token.indexOf('#')+1):"";
        boolean swarm=token.startsWith("/swarm");
        if(reference.isEmpty()&&args.matches("#[0-9]+")){reference=args.substring(1);args="";}
        if(!reference.isEmpty()&&!args.trim().isEmpty()){
            notice.setText("查看原任务请只填命令和任务号。未追加内容，草稿已保留。");return true;
        }
        if(currentGoalSheet!=null)currentGoalSheet.abandon();
        new GoalSheet(field,entry,selection,visible,notice).openPlan(swarm,args,reference);
        return true;
    }

    // One encrypted, local-only file per topic and grant. No transport keys or attachment bytes are persisted.
    private final class GoalSheet {
        final String account=host.personalAccount();
        final CompanyThread thread=companyThread;
        final ConversationList.Entry entry;
        final CustomerSettings.Selection selection;
        final java.util.function.BooleanSupplier visible;
        final EditText field;
        final TextView notice;
        final LinearLayout body=col();
        final TextView progress=text("",14,INK,false);
        final LinearLayout rows=col();
        final CheckBox tools=new CheckBox(a);
        final java.util.Map<Integer,CustomerTurn> inflight=new LinkedHashMap<>();
        final java.util.Map<Integer,StringBuilder> partials=new HashMap<>();
        final List<String> history;
        final List<CustomerFiles.Item> files;
        final String scope,alias;
        final android.util.AtomicFile file;
        org.json.JSONArray plans;
        org.json.JSONObject plan;
        org.json.JSONArray parts;
        Dialog window;
        TextView run,pauseButton,stopButton;
        boolean paused,broken,stopped,waitingForPicker;
        volatile boolean closed;
        final android.os.Handler monitor=new android.os.Handler(android.os.Looper.getMainLooper());
        int parallel;
        final Runnable watchScope=new Runnable(){
            public void run(){
                if(closed)return;
                // A system document picker temporarily stops the activity. No dispatch until foregrounded.
                if(toolPicker.open()){monitor.postDelayed(this,450);return;}
                if(!live()||(selection!=null&&!bound())){
                    abandon();return;
                }
                if(waitingForPicker){
                    waitingForPicker=false;
                    if(!paused&&!stopped&&!broken)dispatch();
                }
                monitor.postDelayed(this,450);
            }
        };
        GoalSheet(EditText field,ConversationList.Entry entry,CustomerSettings.Selection selection,
                java.util.function.BooleanSupplier visible,TextView notice){
            this.field=field;this.entry=entry;this.selection=selection;this.visible=visible;this.notice=notice;
            history=new ArrayList<>(entry.messages);files=new ArrayList<>(entry.documents);
            String owner=CustomerSettings.owner(account);
            String grant=thread==null?"personal":thread.member.org+"\n"+thread.member.id+"\n"+thread.member.revision;
            scope=CustomerTurn.TopicUsage.digest(owner+"\n"+grant+"\n"+entry.localId).replace('/','_');
            alias="u1.local.goals.v1."+owner;
            file=new android.util.AtomicFile(new java.io.File(a.getNoBackupFilesDir(),"goals-"+scope));
        }
        boolean live(){
            return !closed&&visible.getAsBoolean()&&account.equals(host.personalAccount())&&thread==companyThread&&
                field.isAttachedToWindow()&&entry==(thread==null?conversations:thread.records).active&&
                (thread==null?active("chat"):active("company-chat")&&thread.belongs(account,host.selectedCompany()))&&
                overlay==window&&window.isShowing();
        }
        boolean bound(){
            return live()&&!host.frozen()&&selection!=null&&!missingTopicModels.contains(selection.binding)&&
                CustomerSettings.isCurrent(a,account,selection);
        }
        javax.crypto.Cipher cipher(byte[] sealed)throws Exception{
            javax.crypto.Cipher cipher=javax.crypto.Cipher.getInstance("AES/GCM/NoPadding");
            CustomerSettings.DeviceKeys keys=new CustomerSettings.DeviceKeys();
            if(sealed==null)cipher.init(javax.crypto.Cipher.ENCRYPT_MODE,keys.get(alias,true));
            else cipher.init(javax.crypto.Cipher.DECRYPT_MODE,keys.get(alias,false),
                new javax.crypto.spec.GCMParameterSpec(128,sealed,0,12));
            cipher.updateAAD(scope.getBytes(java.nio.charset.StandardCharsets.UTF_8));return cipher;
        }
        org.json.JSONArray read()throws Exception{
            byte[] sealed;
            try{sealed=file.readFully();}
            catch(java.io.FileNotFoundException missing){
                if(file.getBaseFile().exists())throw missing;
                return new org.json.JSONArray();
            }
            byte[] clear=cipher(sealed).doFinal(sealed,12,sealed.length-12);
            try{return new org.json.JSONArray(new String(clear,java.nio.charset.StandardCharsets.UTF_8));}
            finally{Arrays.fill(clear,(byte)0);}
        }
        boolean save(){
            if(broken)return false;
            try{
                javax.crypto.Cipher c=cipher(null);
                byte[] plain=plans.toString().getBytes(java.nio.charset.StandardCharsets.UTF_8);
                byte[] sealed;
                try{sealed=c.doFinal(plain);}finally{Arrays.fill(plain,(byte)0);}
                java.io.FileOutputStream stream=file.startWrite();
                try{stream.write(c.getIV());stream.write(sealed);file.finishWrite(stream);}
                catch(Exception failure){file.failWrite(stream);throw failure;}
                return true;
            }catch(Exception failure){
                broken=true;progress.setText("未能保存本机任务记录，已停止新增派发。原稿保留，请核对用量。");
                notice.setText(progress.getText());return false;
            }
        }
        void put(org.json.JSONObject row,String key,Object value){
            try{row.put(key,value);}catch(org.json.JSONException impossible){throw new IllegalStateException(impossible);}
        }
        boolean accessible(org.json.JSONObject task){
            String binding=task.optString("modelScope");
            return binding.isEmpty()||selection!=null&&selection.draftScope.equals(binding);
        }
        void openPlan(boolean swarm,String input,String reference){
            try{plans=read();}catch(Exception unavailable){notice.setText("无法读取本话题任务，未覆盖记录或发送。");return;}
            org.json.JSONObject found=null;
            for(int i=0;i<plans.length();i++){
                org.json.JSONObject task=plans.optJSONObject(i);
                if(task!=null&&accessible(task)&&task.optString("id").equals(reference))found=task;
            }
            if(!reference.isEmpty()&&found==null){notice.setText("当前话题和模型下没有此任务。原稿已保留。");return;}
            if(reference.isEmpty()&&!input.trim().isEmpty()){
                for(int i=plans.length()-1;i>=0;i--){
                    org.json.JSONObject task=plans.optJSONObject(i);
                    if(task!=null&&accessible(task)&&task.optBoolean("swarm")==swarm&&input.equals(task.optString("command"))){
                        found=task;break;
                    }
                }
            }
            if(found!=null)showTask(found);
            else{
                final String originalInput=input;
                java.util.regex.Matcher width=java.util.regex.Pattern.compile("^([0-9]+)路(?:\\r\\n|[\\s\\p{Z}])").matcher(input);
                String count="";
                if(swarm&&width.find()){count=width.group(1);input=input.substring(width.end());}
                final String initialText=input;
                body.addView(text(swarm?"每行一个独立任务，确认后并行执行。":"第一行是目标，后续各行是依次执行的步骤。",14,INK,false));
                EditText content=new EditText(a);content.setHint(swarm?"每行一项":"目标和步骤");content.setText(input);
                content.setTextColor(INK);content.setMinLines(3);body.addView(content);
                EditText lanes=new EditText(a);lanes.setText(count);lanes.setTextColor(INK);
                lanes.setHint("并发数，留空为全部子任务");lanes.setInputType(InputType.TYPE_CLASS_NUMBER);
                if(swarm)body.addView(lanes);
                body.addView(button("保存计划",true,()->{
                    if(!live()||host.frozen()||broken)return;
                    String raw=content.getText().toString();
                    if(raw.trim().isEmpty()){progress.setText("请填写目标或子任务。");return;}
                    List<String> lines=new ArrayList<>();
                    for(String line:raw.split("\\r\\n|\\r|\\n",-1))if(!line.trim().isEmpty())lines.add(line);
                    int widthValue=1;
                    if(swarm){
                        String value=lanes.getText().toString();
                        try{widthValue=value.isEmpty()?lines.size():Integer.parseInt(value);}
                        catch(NumberFormatException invalid){widthValue=0;}
                        if(widthValue<1){progress.setText("请填写有效的并发数。");return;}
                    }
                    org.json.JSONObject task=new org.json.JSONObject();
                    put(task,"id",Long.toString(System.currentTimeMillis()));put(task,"raw",raw);
                    if(initialText.equals(raw)&&!originalInput.trim().isEmpty())put(task,"command",originalInput);
                    put(task,"swarm",swarm);put(task,"width",widthValue);
                    org.json.JSONArray jobs=new org.json.JSONArray();
                    if(lines.size()==1)lines.set(0,raw);
                    String title=!swarm&&lines.size()>1?lines.remove(0):null;
                    for(String line:lines){
                        org.json.JSONObject job=new org.json.JSONObject();
                        put(job,"question",title==null?line:title+"\n"+line);
                        jobs.put(job);
                    }
                    put(task,"jobs",jobs);plans.put(task);
                    if(save()){showTask(task);notice.setText("已保存本机任务 #"+task.optString("id")+"，未自动发送。");}
                }),lp(-1,-2,8));
                body.addView(progress);
                for(int i=plans.length()-1;i>=0;i--){
                    org.json.JSONObject task=plans.optJSONObject(i);
                    if(task==null||!accessible(task))continue;
                    body.addView(button((task.optBoolean("swarm")?"蜂群":"目标")+" #"+task.optString("id"),
                        false,()->{if(live())showTask(task);}),lp(-1,-2,5));
                }
            }
            dialog("本话题任务",body);window=overlay;currentGoalSheet=this;
            window.setOnDismissListener(d->abandon());
            monitor.postDelayed(watchScope,450);
        }
        void abandon(){
            if(closed)return;
            closed=true;monitor.removeCallbacks(watchScope);cancelRunning();
            if(currentGoalSheet==this)currentGoalSheet=null;
            if(window!=null&&window.isShowing())window.dismiss();
        }
        boolean takeResult(int index,CustomerTurn turn){
            if(inflight.get(index)!=turn)return false;
            if(!bound()){
                // The response belongs to its original receipt only. Never show it in the new scope.
                abandon();return false;
            }
            inflight.remove(index);partials.remove(index);
            return true;
        }
        void showTask(org.json.JSONObject task){
            body.removeAllViews();plan=task;parts=task.optJSONArray("jobs");parallel=task.optInt("width",1);
            stopped=task.optBoolean("stopped");
            body.addView(text((task.optBoolean("swarm")?"蜂群":"目标")+" #"+task.optString("id")+
                " · "+parts.length()+" 项 · 并发 "+Math.min(parallel,parts.length()),16,INK,true));
            TextView source=text(task.optString("raw"),14,INK,false);source.setTextIsSelectable(true);body.addView(source);
            body.addView(text(selection==null?"先保存计划，再返回对话选择模型。":selection.profile.model+
                (selection.profile.freeZone()?" · 免费算力":" · 按当前连接计费")+
                "\n每项使用当前话题的对话记录"+(thread!=null&&thread.employee!=null?"与当前岗位信息":"")+
                (files.isEmpty()?"。":"，并分别发送当前 "+files.size()+" 份附件。")+
                "关闭会停止等待，在途请求可能仍产生用量。",13,INK,false),lp(-1,-2,8));
            run=button("确认执行",true,()->{
                if(!bound()||broken||stopped||!inflight.isEmpty()||entry.sending)return;
                if(!sameInputs()){
                    progress.setText("话题或附件已变化，请重新打开计划核对。");return;
                }
                put(plan,"modelScope",selection.draftScope);
                if(!save())return;
                paused=false;dispatch();
            });
            pauseButton=button("暂停",false,()->{
                if(!live()||stopped||broken)return;
                if(paused&&!bound())return;
                paused=!paused;
                if(paused)render();else dispatch();
            });
            stopButton=button("停止任务",false,()->{
                if(!live())return;
                stopped=true;put(plan,"stopped",true);cancelRunning();save();render();
            });
            tools.setText("允许请求读取文本文件，每次选档后再确认");tools.setTextColor(INK);
            tools.setChecked(selection!=null&&selection.revision.equals(textToolGrants.get(entry)));
            body.addView(tools,lp(-1,-2,6));
            body.addView(progress,lp(-1,-2,8));
            body.addView(run,lp(-1,-2,5));
            body.addView(pauseButton,lp(-1,-2,5));
            body.addView(stopButton,lp(-1,-2,5));
            body.addView(rows);render();
        }
        void render(){
            if(closed||broken)return;
            rows.removeAllViews();
            int completed=0,unresolved=0,unstarted=0,usagePending=0;
            for(int i=0;i<parts.length();i++){
                org.json.JSONObject job=parts.optJSONObject(i);
                boolean active=inflight.containsKey(i);
                if(job.has("answer"))completed++;
                else if(!job.has("request"))unstarted++;
                else if(!active)unresolved++;
                if(!active&&job.has("request")&&!job.optBoolean("usageKnown"))usagePending++;
                String state=active?"执行中":job.optString("receipt",job.has("request")?"上次请求待核，未自动重发。":stopped?"已停止":"未发送");
                TextView row=text((i+1)+" · "+job.optString("question")+"\n"+state+
                    (job.has("request")?"\n请求号 "+job.optString("request"):"")+
                    (job.has("answer")?"\n"+job.optString("answer"):active?"\n"+partials.get(i):
                        job.has("partial")?"\n未完成的回复（不计入后续步骤）\n"+job.optString("partial"):""),14,INK,false);
                row.setTextIsSelectable(true);rows.addView(row,lp(-1,-2,10));
            }
            boolean blocked=!plan.optBoolean("swarm")&&unresolved>0;
            progress.setText((stopped?"已停止":paused&&unstarted>0?
                (inflight.isEmpty()?"已暂停":"已暂停后续派发，在途请求继续"):inflight.isEmpty()?
                unresolved>0?"有未完成请求，未重发":unstarted==0?"已完成":"待确认":"执行中")+" · 完成 "+completed+"/"+parts.length()+
                " · 在途 "+inflight.size()+" · 未完成需核对 "+unresolved+
                (usagePending>0?" · 用量待核 "+usagePending+" 项":"")+
                (blocked?"\n前一步未完成，不会跳过继续。":""));
            run.setVisibility(!stopped&&!paused&&inflight.isEmpty()&&unstarted>0&&!blocked?View.VISIBLE:View.GONE);
            tools.setVisibility(run.getVisibility());
            run.setEnabled(selection!=null);
            run.setText(plan.has("modelScope")?"确认执行未发送的任务":"确认执行");
            pauseButton.setText(paused?"继续":"暂停后续派发");
            pauseButton.setVisibility(!stopped&&!blocked&&(paused||!inflight.isEmpty())&&unstarted>0?View.VISIBLE:View.GONE);
            stopButton.setVisibility(!stopped&&(unstarted>0||!inflight.isEmpty())?View.VISIBLE:View.GONE);
        }
        boolean sameInputs(){
            return !entry.sending&&entry.documents.equals(files)&&entry.messages.equals(history);
        }
        void dispatch(){
            if(closed||broken||stopped)return;
            if(toolPicker.open()){waitingForPicker=!paused;render();return;}
            if(!bound()){paused=true;render();return;}
            if(!sameInputs()){
                paused=true;render();
                progress.append("\n话题或附件已变化，请重新打开计划核对。");
                pauseButton.setVisibility(View.GONE);
                return;
            }
            if(!paused){
                for(int i=0;i<parts.length()&&inflight.size()<parallel;i++){
                    org.json.JSONObject job=parts.optJSONObject(i);
                    if(job.has("answer"))continue;
                    if(job.has("request")){
                        if(!plan.optBoolean("swarm"))break;
                        continue;
                    }
                    if(!bound()||broken||stopped)break;
                    sendPart(i,job);
                }
            }
            render();
        }
        void sendPart(int index,org.json.JSONObject job){
            List<String> context=new ArrayList<>(history);
            if(!plan.optBoolean("swarm"))for(int i=0;i<index;i++){
                org.json.JSONObject prior=parts.optJSONObject(i);
                context.add(prior.optString("question"));context.add(prior.optString("answer"));
            }
            String request=UUID.randomUUID().toString();
            job.remove("receipt");job.remove("partial");job.remove("usageKnown");
            put(job,"request",request);
            if(!save())return;
            final java.util.function.Supplier<UnifiedMembership.PrivateAccess> check=thread==null?null:
                host.privateAuthority(thread.member,thread.employee,thread);
            final java.util.concurrent.atomic.AtomicReference<UnifiedMembership.PrivateAccess> last=
                new java.util.concurrent.atomic.AtomicReference<>(UnifiedMembership.PrivateAccess.UNAVAILABLE);
            CustomerTurn turn=new CustomerTurn(a,account,selection,()->!closed&&visible.getAsBoolean(),check==null?null:()->{
                last.set(check.get());return last.get()==UnifiedMembership.PrivateAccess.ALLOWED;
            },()->{
                boolean notify=live()&&thread!=null;
                abandon();
                if(notify)companyChatDenied(thread,last.get());
            },thread==null?null:thread.employee);
            turn.meter=new CustomerTurn.TopicUsage(a,account,thread==null?null:thread.member,entry.localId.toString(),selection);
            turn.usageKind=(plan.optBoolean("swarm")?"蜂群":"目标")+" #"+plan.optString("id")+" · "+(index+1);
            turn.usageRequest=request;
            turn.allowTextTool=tools.isChecked();turn.toolPicker=toolPicker;
            inflight.put(index,turn);partials.put(index,new StringBuilder());
            boolean stream=selection.profile.protocol!=CustomerTransport.Protocol.GEMINI||selection.profile.geminiStream();
            turn.start(context,job.optString("question"),stream,files,delta->{
                if(!live()||inflight.get(index)!=turn||index>=rows.getChildCount())return;
                partials.get(index).append(delta);((TextView)rows.getChildAt(index)).append(delta);
            },result->{
                if(!takeResult(index,turn))return;
                put(job,"receipt",DirectReceipt.describe(result,selection.profile.model)+turn.toolSummary());
                put(job,"usageKnown",turn.allUsageKnown(result));
                if(DirectReceipt.complete(result,selection.profile.model))put(job,"answer",result.text);
                else if(!DirectReceipt.partial(result,selection.profile.model).isEmpty())
                    put(job,"partial",result.text);
                if(save())dispatch();
            },error->{
                StringBuilder partial=partials.get(index);
                if(!takeResult(index,turn))return;
                put(job,"receipt",error);
                if(!turn.dispatched()){job.remove("request");paused=true;}
                else if(partial!=null&&partial.length()>0)put(job,"partial",partial.toString());
                if(save())dispatch();
            });
        }
        void cancelRunning(){
            if(inflight.isEmpty())return;
            for(Map.Entry<Integer,CustomerTurn> row:inflight.entrySet()){
                CustomerTurn turn=row.getValue();turn.cancel();
                org.json.JSONObject job=parts.optJSONObject(row.getKey());
                if(!turn.dispatched())job.remove("request");
                else if(stopped&&partials.get(row.getKey()).length()>0)
                    put(job,"partial",partials.get(row.getKey()).toString());
                put(job,"receipt",turn.dispatched()?"已停止等待，不再重发。请按原请求号核对本话题用量。":
                    stopped?"已停止，未发送。":"已中断，未发送，可重新确认执行。");
            }
            inflight.clear();partials.clear();save();
        }
    }
