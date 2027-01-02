package com.xuanjun.customer.review;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.StandardCharsets;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;
import java.util.function.Consumer;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;
import com.xuanjun.customer.review.CustomerTransport.Protocol;

/** Parses only. Tool/unsupported output remains available in Result.raw, never executed. */
final class CustomerFrames {
    private final CustomerTransport.Profile profile;
    private final CustomerTransport owner;
    private final Consumer<byte[]> frame;
    private final Consumer<String> delta;
    private final ByteArrayOutputStream event=new ByteArrayOutputStream();
    private boolean cr, started, ended, done, invalid, measured, wrongModel, streaming;
    private int lineBytes,index;
    private String responseId, block;
    private final JSONObject counts=new JSONObject();
    final StringBuilder answer=new StringBuilder();
    String model,finish;
    boolean tools;

    CustomerFrames(CustomerTransport.Profile profile,CustomerTransport owner,Consumer<byte[]> frame,Consumer<String> delta){
        this.profile=profile;this.owner=owner;this.frame=frame;this.delta=delta;
    }
    private static void require(boolean ok)throws JSONException{
        if(!ok)throw new JSONException("Unexpected customer packet");
    }
    private static String decode(byte[] bytes)throws CharacterCodingException{
        return StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(bytes)).toString();
    }
    private static String string(Object value)throws JSONException{
        require(value instanceof String);return (String)value;
    }
    private static long count(Object value)throws JSONException{
        require(value instanceof Integer||value instanceof Long);
        long n=((Number)value).longValue();require(n>=0);return n;
    }

    // Inspect routing fields without reserializing the customer's bytes.
    static boolean request(CustomerTransport.Profile p,byte[] bytes,boolean geminiStream)throws IOException{
        try{
            JSONTokener reader=new JSONTokener(decode(bytes));
            require(reader.nextClean()=='{');
            Set<String> seen=new HashSet<>();
            boolean stream=false,gemini=p.protocol==Protocol.GEMINI;
            while(true){
                String key=string(reader.nextValue());
                require(reader.nextClean()==':'&&seen.add(key.toLowerCase(Locale.ROOT)));
                Object value=reader.nextValue();
                if(key.equalsIgnoreCase("model"))require(!gemini&&key.equals("model")&&p.model.equals(value));
                if(key.equalsIgnoreCase("stream")){
                    require(!gemini&&key.equals("stream")&&value instanceof Boolean);
                    stream=(Boolean)value;
                }
                if(p.protocol==Protocol.CLAUDE&&key.equalsIgnoreCase("max_tokens"))
                    require(key.equals("max_tokens")&&count(value)>0);
                char separator=reader.nextClean();
                if(separator=='}')break;
                require(separator==',');
            }
            require(reader.nextClean()==0);
            if(gemini){require(seen.contains("contents"));return geminiStream;}
            require(seen.contains("model"));
            if(p.protocol==Protocol.CLAUDE)require(seen.contains("max_tokens")&&seen.contains("messages"));
            return stream;
        }catch(JSONException|CharacterCodingException malformed){
            throw new IOException("Invalid UTF-8 request or inconsistent model selection");
        }
    }

    // Frame boundaries are independent of TCP reads, including split CRLF and multibyte text.
    void feed(byte[] bytes,int length)throws IOException{
        streaming=true;
        for(int i=0;i<length;i++){
            int b=bytes[i]&255;
            if(cr){
                cr=false;
                if(b=='\n'){event.write(b);line();continue;}
                line();
            }
            event.write(b);
            if(b=='\r')cr=true;
            else if(b=='\n')line();
            else lineBytes++;
        }
    }
    private void line()throws IOException{
        if(lineBytes!=0){lineBytes=0;return;}
        byte[] raw=event.toByteArray();event.reset();
        owner.check();
        if(frame!=null)frame.accept(raw.clone());
        owner.check();
        if(invalid)return;
        try{
            StringBuilder data=new StringBuilder();
            boolean found=false;
            for(String line:decode(raw).split("\\r\\n|\\n|\\r")){
                if(!line.startsWith("data:")&&!line.equals("data"))continue;
                if(found)data.append('\n');
                found=true;
                if(line.length()>5)data.append(line.substring(line.startsWith("data: ")?6:5));
            }
            if(!found)return;
            require(!done);
            if("[DONE]".contentEquals(data)){done=true;return;}
            parse(data.toString(),true);
        }catch(JSONException|CharacterCodingException bad){invalid=true;}
    }
    void interrupt(){invalid=true;}
    String replyText(){
        if(wrongModel||answer.length()==0)return null;
        if(model==null&&(profile.protocol==Protocol.CHAT||profile.protocol==Protocol.RESPONSES))return null;
        return answer.toString();
    }
    void end(boolean stream,byte[] bytes)throws IOException{
        if(stream){
            if(cr){cr=false;line();}
            if(event.size()!=0||profile.protocol==Protocol.CHAT&&!done)invalid=true;
        }else{
            try{
                parse(decode(bytes),false);
                if(delta!=null&&complete()){owner.check();delta.accept(answer.toString());owner.check();}
            }
            catch(JSONException|CharacterCodingException bad){invalid=true;}
        }
    }
    private void bind(JSONObject doc,String modelKey,String idKey)throws JSONException{
        if(!doc.isNull(modelKey)){
            // A rejected reply can still carry the provider's usage. Never resume a mismatched stream.
            String actual=string(doc.opt(modelKey));
            if(!wrongModel)model=actual;
            if(!profile.model.equals(actual)){wrongModel=true;answer.setLength(0);}
        }
        if(!doc.isNull(idKey)){
            String id=string(doc.opt(idKey));
            require(responseId==null||responseId.equals(id));responseId=id;
        }
    }
    private void append(String text)throws IOException{
        if(wrongModel)return;
        answer.append(text);
        if(streaming&&model!=null&&delta!=null&&!tools&&!text.isEmpty()){
            owner.check();delta.accept(text);owner.check();
        }
    }
    private void parse(String data,boolean stream)throws JSONException,IOException{
        JSONTokener tokener=new JSONTokener(data);
        Object value=tokener.nextValue();
        require(value instanceof JSONObject&&tokener.nextClean()==0);
        JSONObject doc=(JSONObject)value;
        if(!doc.isNull("error")||"error".equals(doc.optString("type"))){
            measure(doc,true);
            invalid=true;
            if(profile.protocol!=Protocol.RESPONSES||stream)return;
        }
        switch(profile.protocol){
            case CHAT:chat(doc,stream);break;
            case RESPONSES:responses(doc,stream);break;
            case CLAUDE:claude(doc,stream);break;
            case GEMINI:gemini(doc);break;
        }
    }
    private void chat(JSONObject doc,boolean stream)throws JSONException,IOException{
        bind(doc,"model","id");
        JSONArray choices=doc.getJSONArray("choices");
        if(choices.length()==0){if(ended)measure(doc,true);return;}
        require(!ended&&choices.length()==1);
        JSONObject item=choices.getJSONObject(0);
        require(item.isNull("index")||count(item.opt("index"))==0);
        JSONObject msg=item.getJSONObject(stream?"delta":"message");
        if(!msg.isNull("role")){require("assistant".equals(msg.opt("role")));started=true;}
        if(!msg.isNull("function_call")||!msg.isNull("tool_calls")&&msg.getJSONArray("tool_calls").length()>0)tools=true;
        require(msg.isNull("refusal")&&msg.isNull("audio"));
        if(!msg.isNull("content"))append(string(msg.opt("content")));
        if(!item.isNull("finish_reason")){
            finish=string(item.opt("finish_reason"));ended=true;
            if("tool_calls".equals(finish)||"function_call".equals(finish))tools=true;
            measure(doc,true);
        }
    }
    private void responses(JSONObject frame,boolean stream)throws JSONException,IOException{
        require(!ended);
        String type=frame.optString("type");
        JSONObject doc=stream?frame.optJSONObject("response"):frame;
        if(doc!=null)bind(doc,"model","id");
        if(stream&&type.equals("response.output_text.delta")){
            append(string(frame.opt("delta")));return;
        }
        if(stream&&(type.equals("response.output_item.added")||type.equals("response.output_item.done"))){
            String itemType=frame.getJSONObject("item").optString("type");
            if(!itemType.equals("message")&&!itemType.equals("reasoning"))tools=true;
        }
        if(stream&&!type.equals("response.completed")&&!type.equals("response.failed")&&!type.equals("response.incomplete"))return;
        require(doc!=null);
        finish=doc.optString("status","");ended=true;measure(doc,true);
        if(stream&&!type.equals("response.completed")||!doc.isNull("error")||!doc.isNull("incomplete_details")){
            invalid=true;
            JSONObject details=doc.optJSONObject("incomplete_details");
            if(details!=null)finish=details.optString("reason",finish);
        }
        StringBuilder finalText=new StringBuilder();
        JSONArray items=doc.getJSONArray("output");
        for(int i=0;i<items.length();i++){
            JSONObject item=items.getJSONObject(i);
            String kind=item.optString("type");
            if("reasoning".equals(kind))continue;
            if(!"message".equals(kind)){tools=true;continue;}
            require("assistant".equals(item.opt("role")));
            if(!"completed".equals(item.opt("status")))invalid=true;
            JSONArray content=item.getJSONArray("content");
            for(int j=0;j<content.length();j++){
                JSONObject part=content.getJSONObject(j);
                require("output_text".equals(part.opt("type")));
                finalText.append(string(part.opt("text")));
            }
        }
        if(answer.length()==0)append(finalText.toString());
        else require(answer.toString().contentEquals(finalText));
    }
    private void claude(JSONObject doc,boolean stream)throws JSONException,IOException{
        String kind=doc.optString("type");
        if(stream&&kind.equals("ping"))return;
        require(!ended);
        if(!stream||kind.equals("message_start")){
            JSONObject msg=stream?doc.getJSONObject("message"):doc;
            require(!started&&"assistant".equals(msg.opt("role")));
            bind(msg,"model","id");started=true;
            measure(msg,!stream);
            JSONArray content=msg.optJSONArray("content");
            if(stream){require(content==null||content.length()==0);return;}
            require(content!=null);
            for(int i=0;i<content.length();i++)startBlock(content.getJSONObject(i));
            finish=string(msg.opt("stop_reason"));ended=true;block=null;return;
        }
        require(started);
        if(kind.equals("message_delta")){
            require(block==null&&finish==null);
            Object reason=doc.getJSONObject("delta").opt("stop_reason");
            if(reason instanceof String)finish=(String)reason;
            measure(doc,true);return;
        }
        if(kind.equals("message_stop")){require(block==null&&finish!=null);ended=true;return;}
        require(finish==null&&count(doc.opt("index"))==index);
        if(kind.equals("content_block_start")){
            require(block==null);startBlock(doc.getJSONObject("content_block"));
        }else if(kind.equals("content_block_delta")){
            require(block!=null);
            JSONObject d=doc.getJSONObject("delta");
            String type=d.optString("type");
            if("text".equals(block)&&"text_delta".equals(type))append(string(d.opt("text")));
            else require(tools||"thinking".equals(block)&&("thinking_delta".equals(type)||"signature_delta".equals(type))||
                         "text".equals(block)&&"citations_delta".equals(type));
        }else{
            require("content_block_stop".equals(kind)&&block!=null&&!doc.optBoolean("incomplete"));
            block=null;index++;
        }
    }
    private void startBlock(JSONObject part)throws IOException,JSONException{
        block=string(part.opt("type"));
        if(block.equals("text"))append(string(part.opt("text")));
        else if(!block.equals("thinking")&&!block.equals("redacted_thinking"))tools=true;
    }
    private void gemini(JSONObject doc)throws JSONException,IOException{
        bind(doc,"modelVersion","responseId");
        JSONObject feedback=doc.optJSONObject("promptFeedback");
        require(feedback==null||feedback.isNull("blockReason"));
        JSONArray list=doc.optJSONArray("candidates");
        if(list==null||list.length()==0){require(!doc.isNull("usageMetadata"));measure(doc,ended);return;}
        require(!ended&&list.length()==1);
        JSONObject candidate=list.getJSONObject(0);
        require(candidate.isNull("index")||count(candidate.opt("index"))==0);
        JSONObject content=candidate.optJSONObject("content");
        if(content!=null){
            require(content.isNull("role")||"model".equals(content.opt("role")));
            JSONArray parts=content.getJSONArray("parts");
            for(int i=0;i<parts.length();i++){
                JSONObject part=parts.getJSONObject(i);
                if(!part.isNull("functionCall"))tools=true;
                else if(!part.isNull("text")){
                    if(!part.optBoolean("thought"))append(string(part.opt("text")));
                }else require(!part.isNull("thoughtSignature"));
            }
        }
        if(!candidate.isNull("finishReason")){finish=string(candidate.opt("finishReason"));ended=true;}
        measure(doc,ended);
    }
    private void measure(JSONObject doc,boolean terminal)throws JSONException{
        boolean gemini=profile.protocol==Protocol.GEMINI;
        JSONObject data=doc.optJSONObject(gemini?"usageMetadata":"usage");
        if(data==null)return;
        boolean claude=profile.protocol==Protocol.CLAUDE;
        if(!claude&&!terminal)return;
        for(java.util.Iterator<String> keys=data.keys();keys.hasNext();){
            String key=keys.next();counts.put(key,data.opt(key));
        }
        if(terminal&&(!claude||data.has("output_tokens")||data.has("total_tokens")))measured=true;
    }
    private long optional(String key)throws JSONException{return counts.has(key)?count(counts.opt(key)):0;}
    CustomerTransport.Usage usage(){
        // A final usage receipt can precede the stream terminator (e.g. Claude message_delta).
        if(!measured)return null;
        try{
            boolean gemini=profile.protocol==Protocol.GEMINI,chat=profile.protocol==Protocol.CHAT;
            String inputKey=gemini?"promptTokenCount":chat?"prompt_tokens":"input_tokens";
            String outputKey=gemini?"candidatesTokenCount":chat?"completion_tokens":"output_tokens";
            String key=gemini?"totalTokenCount":"total_tokens";
            if(!counts.has(inputKey)&&!counts.has(outputKey)&&counts.has(key))
                return new CustomerTransport.Usage(count(counts.opt(key)));
            long input=count(counts.opt(inputKey));
            long output=count(counts.opt(outputKey));
            if(profile.protocol==Protocol.CLAUDE)
                input=Math.addExact(input,Math.addExact(optional("cache_creation_input_tokens"),optional("cache_read_input_tokens")));
            CustomerTransport.Usage usage=new CustomerTransport.Usage(input,output,gemini?optional("thoughtsTokenCount"):0,
                    gemini?optional("toolUsePromptTokenCount"):0);
            return counts.has(key)&&count(counts.opt(key))!=usage.total?null:usage;
        }catch(JSONException|ArithmeticException bad){return null;}
    }
    boolean toolComplete(){
        if(invalid||wrongModel||!ended||!tools)return false;
        switch(profile.protocol){
            case CHAT:return started&&model!=null&&"tool_calls".equals(finish);
            case RESPONSES:return model!=null&&"completed".equals(finish);
            case CLAUDE:return "tool_use".equals(finish);
            default:return "STOP".equals(finish);
        }
    }
    boolean complete(){
        if(invalid||wrongModel||!ended||tools||answer.toString().trim().isEmpty())return false;
        switch(profile.protocol){
            case CHAT:return started&&model!=null&&"stop".equals(finish);
            case RESPONSES:return model!=null&&"completed".equals(finish);
            case CLAUDE:return "end_turn".equals(finish);
            default:return "STOP".equals(finish);
        }
    }
}
