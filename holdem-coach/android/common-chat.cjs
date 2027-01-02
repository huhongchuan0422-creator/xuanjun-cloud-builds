'use strict'
// Build-only adapter. The source passed to adapt is the actual shared WorkspacePages.java.
// Keep widget creation and metrics from its chat() implementation, not review-only state,
// send stubs or activity navigation. No generated Java is copied back into the upstream host.
exports.adapt=function adapt(s){
  const src=s.replace(/\r\n/g,'\n')
  function slice(source,start,end){
    const i=source.indexOf(start),j=source.indexOf(end,i+start.length)
    if(i<0||j<0)throw Error('请核对通用版对话布局锚点 '+start+' / '+end)
    return source.slice(i,j)
  }
  function replace(source,from,to){
    if(!source.includes(from))throw Error('通用版对话布局已变化 '+from)
    return source.replace(from,to)
  }
  const chat=slice(src,'    private void chat(){','    private void settingsForm(')
  const frame=slice(src,'    private void frame(String title,String back){','    private void dock(){')
  if(!frame.includes('circle(0xf479,"打开导航"')||!frame.includes('circle(0xf5c1,"会议通话"')||
     !frame.includes('root.addView(top,')||!frame.includes('scroll.addView(main)'))
    throw Error('通用版对话页头结构变化，请核对事件绑定')
  // Keep titles, pending invitations and drafts scoped to the verified conversation.
  const invite=slice(chat,'LinearLayout align=line();','if(!conversations.active.title')+
    replace(slice(chat,'tap(invite,"邀请成员",','TextView hello='),'this::inviteSheet','inviteMember')
  const greeting=replace(slice(chat,'TextView hello=','for(String msg:conversations.active.messages)'),'main.addView(hello,','messages.addView(hello,')
  let composer=slice(chat,'LinearLayout compose=','Runnable update=')
  composer=replace(composer,'chosenFile=text(conversations.active.attachment,','TextView chosenFile=text("",')
  composer=replace(composer,'chatAttachment=chosenFile;','')
  composer=replace(composer,'this::pickFile','pick')
  composer=replace(composer,'field.setText(conversations.active.draft);','field.setSaveEnabled(false);')
  const fieldActions=replace(slice(chat,'Runnable update=','if(!state.offline)'), 'conversations.active.draft.trim().isEmpty()', 'field.getText().toString().trim().isEmpty()&&!hasFile.getAsBoolean()')
  const tools=slice(chat,'box.setMinimumHeight(', 'tap(tool,name,')
  const end=slice(chat,'LinearLayout.LayoutParams p=weight(dp(44));','root.addView(compose);')+'root.addView(compose);'
  let bubble=slice(src,'TextView bubble=text(line,','\n    }')
  bubble=replace(bubble,'text(line,16,WHITE,false)','text(value,16,own?WHITE:INK,false)')
  bubble=replace(bubble,'bg(0xff175bbf,18,0)','bg(own?0xff175bbf:0xfff0f3f7,18,0)')
  bubble=replace(bubble,'radius,radius,tip,tip,radius,radius});','radius,radius,own?tip:radius,own?tip:radius,own?radius:tip,own?radius:tip});')
  bubble=replace(bubble,'p.gravity=Gravity.END;main.addView(bubble,p);','p.gravity=own?Gravity.END:Gravity.START;messages.addView(bubble,p);')
  const code=`
    static final class CoachComposer {
        final LinearLayout frame,body,messages;
        final ScrollView scroller;
        final EditText field;
        final TextView attachment,action;
        CoachComposer(LinearLayout frame,LinearLayout body,LinearLayout messages,ScrollView scroller,
                      EditText field,TextView attachment,TextView action){
            this.frame=frame;this.body=body;this.messages=messages;this.scroller=scroller;
            this.field=field;this.attachment=attachment;this.action=action;
        }
    }
    void coachGreeting(LinearLayout messages){
        ${greeting}
    }
    void coachMessage(LinearLayout messages,String value,boolean own){
        ${bubble}
    }
    CoachComposer coachConversation(Runnable menu,Runnable call,Runnable inviteMember,Runnable pick,
             java.util.function.BooleanSupplier hasFile,java.util.function.BiConsumer<String,EditText> quick){
        page="chat";
        frame("对话",null);
        LinearLayout titleBar=(LinearLayout)root.getChildAt(0);
        tap(titleBar.getChildAt(0),"打开导航",menu);
        tap(titleBar.getChildAt(titleBar.getChildCount()-1),"会议通话",call);
        ${invite}
        LinearLayout messages=col();
        main.addView(messages,lp(-1,-2,0));
        ${composer}
        ${fieldActions}
            mic.setContentDescription(empty?"语音转文字":"发送");
        };
        mic.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_YES);
        mic.setFocusable(true);
        field.addTextChangedListener(watch(value->update.run()));update.run();
        ${tools}
            tap(tool,name,()->quick.accept(name,field));
            ${end}
            return new CoachComposer(root,main,messages,scroll,field,chosenFile,mic);
    }
`
  if(/state\.offline|conversations\.active|this::inviteSheet|micNote|this::pickFile|show\("chat-invite"\)/.test(code))throw Error('通用对话插件包含不可用的预览事件')
  return src.slice(0,src.lastIndexOf('}'))+code+'}\n'
}
