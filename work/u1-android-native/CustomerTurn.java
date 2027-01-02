package com.xuanjun.customer.review;

import android.app.Activity;
import java.io.IOException;
import java.util.Arrays;
import java.util.List;
import java.util.function.BooleanSupplier;
import java.util.function.Consumer;

// One direct turn. Only the four selected provider transports see body bytes.
final class CustomerTurn {
    private final Activity activity;
    private final String account;
    private final CustomerSettings.Selection selection;
    private final BooleanSupplier current;
    private final BooleanSupplier authority;
    private final Runnable expired;
    private final EmployeeRole employee;
    private final CustomerTransport transport;
    private volatile boolean cancelled;
    private volatile boolean dispatched;
    BooleanSupplier beforeDispatch;
    Runnable cancelledBeforeSend;
    boolean dispatched(){return dispatched;}
    CustomerTurn(Activity activity,String account,CustomerSettings.Selection selection,BooleanSupplier current,
                 BooleanSupplier authority,Runnable expired){
        this(activity,account,selection,current,authority,expired,null);
    }
    CustomerTurn(Activity activity,String account,CustomerSettings.Selection selection,BooleanSupplier current,
                 BooleanSupplier authority,Runnable expired,EmployeeRole employee){
        this.activity=activity;this.account=account;this.selection=selection;this.current=current;
        this.authority=authority;this.expired=expired;this.employee=employee;
        transport=new CustomerTransport(selection.profile,this::active);
    }
    private boolean foreground(){return !cancelled&&current.getAsBoolean();}
    private boolean authorized(){
        if(!foreground())return false;
        if(authority==null||authority.getAsBoolean())return foreground();
        activity.runOnUiThread(()->{if(foreground())expired.run();});
        return false;
    }
    private boolean active(){
        if(!foreground())return false;
        try{return CustomerSettings.isCurrent(activity,account,selection);}
        catch(Exception unavailable){return false;}
    }
    synchronized void cancel(){
        cancelled=true;
        // Disconnect can block in a TLS provider and must not stall the UI.
        new Thread(transport::cancel,"U1-close-direct").start();
    }
    void start(List<String> history,String question,boolean streaming,Consumer<String> delta,
               Consumer<CustomerTransport.Result> finished,Consumer<String> failed){
        start(history,question,streaming,java.util.Collections.emptyList(),delta,finished,failed);
    }
    void start(List<String> history,String question,boolean streaming,List<CustomerFiles.Item> files,Consumer<String> delta,
               Consumer<CustomerTransport.Result> finished,Consumer<String> failed){
        new Thread(()->{
            byte[] body=null;
            boolean savingRequest=false;
            try{
                if(!active())throw new IOException();
                CustomerTransport.Profile profile=selection.profile;
                Long max=profile.protocol==CustomerTransport.Protocol.CLAUDE?selection.maxTokens:null;
                if(!files.isEmpty()&&!authorized())return;
                List<CustomerPayload.Attachment> ready=files.isEmpty()?java.util.Collections.emptyList():
                    CustomerFiles.confirmed(activity,files,this::active);
                body=CustomerPayload.text(profile,max,history,question,streaming,ready);
                if(employee!=null){
                    byte[] plain=body;
                    try{body=employee.bind(profile.protocol,plain);}
                    finally{Arrays.fill(plain,(byte)0);}
                }
                if(!authorized())return;
                if(!active())throw new IOException();
                savingRequest=beforeDispatch!=null;
                if(savingRequest&&!beforeDispatch.getAsBoolean()){
                    activity.runOnUiThread(()->{if(foreground())failed.accept("本机草稿状态未更新，未发送。请重开聊天重试。");});
                    return;
                }
                synchronized(this){
                    if(!active())throw new IOException("Connection changed before dispatch");
                    dispatched=true;
                }
                CustomerTransport.Result result=transport.send(body,null,part->activity.runOnUiThread(()->{
                    if(active())delta.accept(part);
                }));
                if(!authorized())return;
                activity.runOnUiThread(()->{
                    if(!foreground())return;
                    if(active())finished.accept(result);else failed.accept("连接已变更，未采用回包。");
                });
            }catch(Exception unavailable){
                final String error=dispatched?"未确认厂商的完整回包。实际型号及用量待核，请先核对厂商记录。":
                    files.isEmpty()?"未发送，请核对模型连接和输出设置。":"附件格式不支持、已变化或无法读取，整条未发送。请重新选择。";
                activity.runOnUiThread(()->{if(foreground())failed.accept(error);});
            }finally{
                if(savingRequest&&!dispatched&&cancelledBeforeSend!=null)cancelledBeforeSend.run();
                if(body!=null)Arrays.fill(body,(byte)0);
            }
        },"U1-direct").start();
    }
    static String receipt(CustomerTransport.Result result){
        String actual=result.actualModel==null||result.actualModel.isEmpty()?"厂商未报告实际型号":"实际型号 "+result.actualModel;
        CustomerTransport.Usage used=result.usage;
        if(used==null)return actual+" · 用量待核";
        if(used.input==null||used.output==null)
            return actual+" · 合计 "+used.total+" Token（未分输入和输出）";
        return actual+" · 输入 "+used.input+"，输出 "+used.output+
            (used.thinking>0?"，思考 "+used.thinking:"")+(used.tool>0?"，工具 "+used.tool:"")+"，合计 "+used.total+" Token";
    }
}
