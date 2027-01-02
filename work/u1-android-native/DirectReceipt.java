package com.xuanjun.customer.review;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.Base64;
import java.util.List;

// Scope is a single topic and its bound model revision. Neither hashes nor receipts go over the wire.
final class DirectReceipt {
    private DirectReceipt(){}
    static String key(String question,List<CustomerFiles.Item> files){
        try{
            MessageDigest hash=MessageDigest.getInstance("SHA-256");
            hash.update(hash.digest(question.getBytes(StandardCharsets.UTF_8)));
            for(CustomerFiles.Item item:files)item.updateDigest(hash);
            return Base64.getEncoder().encodeToString(hash.digest());
        }catch(NoSuchAlgorithmException unavailable){throw new IllegalStateException(unavailable);}
    }
    static boolean complete(CustomerTransport.Result result,String selected){
        return result.complete&&!result.hasToolCalls&&result.text!=null&&!result.text.isEmpty()
            &&(result.actualModel==null||result.actualModel.isEmpty()||selected.equals(result.actualModel));
    }
    // Display only. Do not put partial model output in receipts, history or command input.
    static String partial(CustomerTransport.Result result,String selected){
        if(result.complete||result.status<200||result.status>=300||result.text==null||result.text.isEmpty()
            ||result.actualModel!=null&&!result.actualModel.isEmpty()&&!selected.equals(result.actualModel))return "";
        return "以下为部分回复，未加入对话历史。\n"+result.text;
    }
    static String describe(CustomerTransport.Result result,String selected){
        boolean reported=result.actualModel!=null&&!result.actualModel.isEmpty();
        String state=reported&&!selected.equals(result.actualModel)?"型号不符，未采用回复。":
            result.hasToolCalls?"厂商请求使用工具，尚未执行。":
            complete(result,selected)?"已收到完整回复。":
            result.status<200||result.status>=300?"厂商返回 HTTP "+result.status+"。":
            result.finishReason==null||result.finishReason.isEmpty()?"回复不完整。":"回复不完整，结束原因 "+result.finishReason+"。";
        return state+"所选型号 "+selected+" · "+CustomerTurn.receipt(result);
    }
}
