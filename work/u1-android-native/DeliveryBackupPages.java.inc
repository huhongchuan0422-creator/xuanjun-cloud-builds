    private void deliveryBackup(boolean restore){
        String account=host.personalAccount();
        java.util.function.BooleanSupplier current=host.currentChat();
        if(account==null||!current.getAsBoolean())return;
        LinearLayout body=col();
        TextView notice=localOptionText("备份只保存到本应用的本机私有目录。卸载或清除应用数据会移除备份。");
        body.addView(notice);
        LinearLayout choices=col();body.addView(choices,lp(-1,-2,8));
        dialog(restore?"从备份恢复":"生成备份",body);
        Dialog window=overlay;
        java.util.function.BooleanSupplier visible=()->current.getAsBoolean()&&active("backup")&&overlay==window&&window.isShowing();
        if(restore){
            deliveryWork(visible,()->new DeliveryBackup(a,account).copies(),copies->{
                if(copies.isEmpty())choices.addView(localOptionText("本机暂无交付备份。"));
                for(DeliveryBackup.Copy copy:copies){
                    String time=java.text.DateFormat.getDateTimeInstance().format(new java.util.Date(copy.createdAt));
                    choices.addView(button(time+" · "+copy.id.toString().substring(0,8),false,()->{
                        choices.removeAllViews();
                        choices.addView(localOptionText("试读将核验并显示这份备份的完整原文。现有草稿不会被覆盖。"));
                        TextView confirm=button("确认试读",true,()->{});
                        choices.addView(confirm,lp(-1,dp(44),8));
                        tap(confirm,"确认试读",()->{
                            confirm.setEnabled(false);
                            deliveryWork(visible,()->new DeliveryBackup(a,account).read(copy.id),draft->{
                                choices.removeAllViews();
                                choices.addView(localOptionText("已恢复原文供核对"));
                                TextView original=text(draft,14,INK,false);
                                original.setTextIsSelectable(true);
                                choices.addView(original,lp(-1,-2,8));
                            },()->notice.setText("这份备份无法核验或读回。请关闭后重试。"));
                        });
                    }),lp(-1,dp(44),6));
                }
            },()->notice.setText("无法读取本机备份列表。"));
            return;
        }
        deliveryWork(visible,()->DeliveryBackup.drafts(a,account),drafts->{
            if(drafts.isEmpty())choices.addView(localOptionText("暂无可备份的本机通用草稿。"));
            for(java.util.Map.Entry<java.util.UUID,String> entry:drafts.entrySet()){
                String draft=entry.getValue();
                int length=draft.codePointCount(0,draft.length());
                String sample=draft.substring(0,draft.offsetByCodePoints(0,Math.min(36,length)));
                String label=sample+(length>36?"…":"")+" · "+entry.getKey().toString().substring(0,8);
                choices.addView(button(label,false,()->{
                    choices.removeAllViews();
                    choices.addView(localOptionText("仅备份以下草稿原文。若其中含密钥、凭据或其他不应备份的内容，请取消。"));
                    choices.addView(text(draft,14,INK,false),lp(-1,-2,8));
                    TextView confirm=button("确认写入本机备份",true,()->{});
                    choices.addView(confirm,lp(-1,dp(44),8));
                    tap(confirm,"确认写入本机备份",()->{
                        confirm.setEnabled(false);
                        deliveryWork(visible,()->{new DeliveryBackup(a,account).create(draft);return true;},done->{
                            choices.removeAllViews();choices.addView(localOptionText("已写入并核验本机备份。"));
                        },()->notice.setText("备份写入或核验失败。请关闭后重试。"));
                    });
                }),lp(-1,dp(44),6));
            }
        },()->notice.setText("暂时无法读取本机草稿。"));
    }

    private <T> void deliveryWork(java.util.function.BooleanSupplier visible,java.util.concurrent.Callable<T> work,
                                  java.util.function.Consumer<T> complete,Runnable failure){
        new Thread(()->{
            if(!visible.getAsBoolean())return;
            try{
                T result=work.call();
                a.runOnUiThread(()->{if(visible.getAsBoolean())complete.accept(result);});
            }catch(Exception unavailable){
                a.runOnUiThread(()->{if(visible.getAsBoolean())failure.run();});
            }
        },"U1-delivery-backup").start();
    }
