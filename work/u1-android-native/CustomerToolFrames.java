package com.xuanjun.customer.review;

import com.xuanjun.customer.review.CustomerTransport.Profile;
import com.xuanjun.customer.review.CustomerTransport.Protocol;
import com.xuanjun.customer.review.CustomerTransport.Result;
import java.io.BufferedReader;
import java.io.ByteArrayInputStream;
import java.io.InputStreamReader;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.Iterator;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.TreeMap;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Protocol only. No provider-specified paths, file access, dispatch or implicit consent. */
final class CustomerToolFrames {
    private static final String NAME="read_selected_text";
    private static final String DESCRIPTION="请用户选择一个本机 TXT 或 MD 文件，预览并确认后仅返回本次正文。不接受路径或其他参数。";
    private final Profile profile;
    private final JSONArray output=new JSONArray();
    private final List<String> ids=new ArrayList<>();
    private boolean consumed;

    private CustomerToolFrames(Profile profile){this.profile=profile;}
    private static void require(boolean ok)throws JSONException{
        if(!ok)throw new JSONException("Inconsistent text tool turn");
    }
    private static String string(Object value)throws JSONException{
        require(value instanceof String);
        return (String)value;
    }
    private static int index(JSONObject item,String key)throws JSONException{
        Object n=item.opt(key);
        require(n instanceof Integer&&((Integer)n)>=0);
        return (Integer)n;
    }
    private static JSONObject packet(Profile profile,byte[] original)throws Exception{
        JSONObject body=new JSONObject(StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(original)).toString());
        require(profile.protocol==Protocol.GEMINI?!body.has("model"):profile.model.equals(body.opt("model")));
        return body;
    }
    private static JSONObject definition(Protocol protocol)throws JSONException{
        JSONObject spec=new JSONObject().put("name",NAME).put("description",DESCRIPTION);
        if(protocol==Protocol.GEMINI)return new JSONObject().put("functionDeclarations",new JSONArray().put(spec));
        JSONObject schema=new JSONObject().put("type","object").put("properties",new JSONObject())
            .put("additionalProperties",false);
        if(protocol==Protocol.CLAUDE)return spec.put("input_schema",schema);
        spec.put("parameters",schema);
        if(protocol==Protocol.RESPONSES)return spec.put("type","function");
        return new JSONObject().put("type","function").put("function",spec);
    }
    private static boolean declared(Protocol protocol,JSONArray tools)throws JSONException{
        int found=0;
        for(int i=0;i<tools.length();i++){
            JSONObject tool=tools.getJSONObject(i);
            if(protocol==Protocol.GEMINI){
                JSONArray list=tool.optJSONArray("functionDeclarations");
                if(list!=null)for(int j=0;j<list.length();j++)
                    if(NAME.equals(list.getJSONObject(j).opt("name")))found++;
            }else{
                if(protocol!=Protocol.CLAUDE&&!"function".equals(tool.opt("type")))continue;
                if(protocol==Protocol.CHAT)tool=tool.getJSONObject("function");
                if(NAME.equals(tool.opt("name")))found++;
            }
        }
        require(found<=1);
        return found==1;
    }
    static byte[] declare(Profile profile,byte[] original)throws Exception{
        JSONObject body=packet(profile,original);
        JSONArray tools=body.has("tools")?body.getJSONArray("tools"):new JSONArray();
        require(!declared(profile.protocol,tools));
        body.put("tools",tools.put(definition(profile.protocol)));
        return body.toString().getBytes(StandardCharsets.UTF_8);
    }
    int count(){return ids.size();}

    static CustomerToolFrames read(Profile profile,Result result,Set<String> seen)throws Exception{
        require(result.toolComplete&&result.hasToolCalls&&result.status>=200&&result.status<300);
        require(profile.model.equals(result.actualModel)||profile.protocol==Protocol.GEMINI&&result.actualModel==null);
        CustomerToolFrames turn=new CustomerToolFrames(profile);
        if(result.stream)turn.stream(result.raw);
        else{
            JSONObject doc=new JSONObject(StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(result.raw)).toString());
            switch(profile.protocol){
                case CHAT:
                    JSONArray choices=doc.getJSONArray("choices");
                    require(choices.length()==1);
                    JSONObject choice=choices.getJSONObject(0);
                    require("tool_calls".equals(choice.opt("finish_reason")));
                    turn.chat(choice.getJSONObject("message"));break;
                case RESPONSES:turn.responses(doc);break;
                case CLAUDE:
                    require("tool_use".equals(doc.opt("stop_reason")));
                    JSONArray blocks=doc.getJSONArray("content");
                    for(int i=0;i<blocks.length();i++)turn.claude(blocks.getJSONObject(i));
                    break;
                case GEMINI:
                    require("STOP".equals(doc.getJSONArray("candidates").getJSONObject(0).opt("finishReason")));
                    turn.gemini(doc);break;
            }
        }
        require(!turn.ids.isEmpty());
        Set<String> batch=new HashSet<>();
        synchronized(seen){
            for(String id:turn.ids)if(id!=null)require(batch.add(id)&&!seen.contains(id));
            seen.addAll(batch);
        }
        return turn;
    }
    private void call(JSONObject fn,Object id)throws JSONException{
        require(NAME.equals(fn.opt("name")));
        if(id==null&&profile.protocol==Protocol.GEMINI){ids.add(null);return;}
        String key=string(id);
        require(!key.trim().isEmpty());
        ids.add(key);
    }
    private static void emptyArgs(Object value)throws JSONException{
        require(string(value).matches("[ \\t\\r\\n]*\\{[ \\t\\r\\n]*\\}[ \\t\\r\\n]*"));
    }
    private void chat(JSONObject msg)throws JSONException{
        require("assistant".equals(msg.opt("role"))&&msg.isNull("function_call")&&msg.isNull("refusal"));
        JSONArray calls=msg.getJSONArray("tool_calls");
        for(int i=0;i<calls.length();i++){
            JSONObject entry=calls.getJSONObject(i),fn=entry.getJSONObject("function");
            require("function".equals(entry.opt("type")));
            emptyArgs(fn.opt("arguments"));
            call(fn,entry.opt("id"));
        }
        output.put(msg);
    }
    private void responses(JSONObject doc)throws JSONException{
        require("completed".equals(doc.opt("status"))&&doc.isNull("incomplete_details")&&doc.isNull("error"));
        JSONArray items=doc.getJSONArray("output");
        Set<String> itemIds=new HashSet<>();
        for(int i=0;i<items.length();i++){
            JSONObject item=items.getJSONObject(i);
            if(!item.isNull("id"))require(itemIds.add(string(item.opt("id"))));
            require(item.isNull("status")||"completed".equals(item.opt("status")));
            String type=string(item.opt("type"));
            if("function_call".equals(type)){
                emptyArgs(item.opt("arguments"));
                call(item,item.opt("call_id"));
            }else require("reasoning".equals(type)||"message".equals(type));
            output.put(item);
        }
    }
    private void claude(JSONObject block)throws JSONException{
        String type=string(block.opt("type"));
        if("tool_use".equals(type)){
            require(block.isNull("toolset_name")&&block.getJSONObject("input").length()==0);
            call(block,block.opt("id"));
        }else require("text".equals(type)||"thinking".equals(type)||"redacted_thinking".equals(type));
        output.put(block);
    }
    private void gemini(JSONObject doc)throws JSONException{
        JSONArray candidates=doc.optJSONArray("candidates");
        if(candidates==null||candidates.length()==0)return;
        require(candidates.length()==1);
        JSONObject content=candidates.getJSONObject(0).optJSONObject("content");
        if(content==null)return;
        require(content.isNull("role")||"model".equals(content.opt("role")));
        JSONArray parts=content.getJSONArray("parts");
        for(int i=0;i<parts.length();i++){
            JSONObject part=parts.getJSONObject(i);
            if(part.has("functionCall")){
                JSONObject fn=part.getJSONObject("functionCall");
                require(!fn.has("args")||fn.getJSONObject("args").length()==0);
                require(fn.isNull("partialArgs")&&(!fn.has("willContinue")||Boolean.FALSE.equals(fn.opt("willContinue"))));
                call(fn,fn.opt("id"));
            }
            output.put(part); // Includes the signature on its original part.
        }
    }

    private static void bind(JSONObject obj,String key,Object value)throws JSONException{
        if(value==null||value==JSONObject.NULL)return;
        require(obj.isNull(key)||value.equals(obj.opt(key)));
        obj.put(key,value);
    }
    private static void append(JSONObject target,String key,Object fragment)throws JSONException{
        target.put(key,(target.isNull(key)?"":string(target.opt(key)))+string(fragment));
    }
    private static void responseFragment(JSONObject frame,String type,Map<Integer,JSONObject> calls)throws JSONException{
        boolean item="response.output_item.added".equals(type)||"response.output_item.done".equals(type);
        if(!item&&!"response.function_call_arguments.delta".equals(type)&&
                !"response.function_call_arguments.done".equals(type))return;
        JSONObject fragment=item?frame.getJSONObject("item"):frame;
        if(item&&!"function_call".equals(fragment.opt("type")))return;
        int slot=index(frame,"output_index");
        JSONObject entry=calls.get(slot);
        if(entry==null){entry=new JSONObject();calls.put(slot,entry);}
        bind(entry,"id",fragment.opt(item?"id":"item_id"));
        bind(entry,"call_id",fragment.opt("call_id"));
        bind(entry,"name",fragment.opt("name"));
        if(type.endsWith(".done")){
            String finalArgs=string(fragment.opt("arguments"));
            emptyArgs(finalArgs);
            if(!entry.optString("arguments","").isEmpty())require(entry.opt("arguments").equals(finalArgs));
            entry.put("arguments",finalArgs).put("done",true);
        }else{
            require(!entry.has("done"));
            if(!item)append(entry,"arguments",fragment.opt("delta"));
            else if(!fragment.isNull("arguments"))append(entry,"arguments",fragment.opt("arguments"));
        }
    }
    private void finishResponses(JSONObject doc,Map<Integer,JSONObject> calls)throws JSONException{
        responses(doc);
        for(Map.Entry<Integer,JSONObject> entry:calls.entrySet()){
            JSONObject observed=entry.getValue(),item=output.getJSONObject(entry.getKey());
            require("function_call".equals(item.opt("type")));
            for(String key:new String[]{"id","call_id","name","arguments"}){
                if(observed.isNull(key)||"arguments".equals(key)&&"".equals(observed.opt(key)))continue;
                require(observed.get(key).equals(item.opt(key)));
            }
        }
    }
    private static void chatDelta(JSONObject doc,JSONObject msg,Map<Integer,JSONObject> calls)throws JSONException{
        JSONArray choices=doc.getJSONArray("choices");
        if(choices.length()==0)return;
        JSONObject delta=choices.getJSONObject(0).getJSONObject("delta");
        for(Iterator<String> it=delta.keys();it.hasNext();){
            String key=it.next();
            if("tool_calls".equals(key)||delta.isNull(key))continue;
            Object part=delta.get(key);
            if(part instanceof String&&!"role".equals(key))append(msg,key,part);
            else if(part instanceof JSONArray){
                JSONArray fragments=(JSONArray)part,values=msg.has(key)?msg.getJSONArray(key):new JSONArray();
                for(int i=0;i<fragments.length();i++)values.put(fragments.get(i));
                msg.put(key,values);
            }else bind(msg,key,part);
        }
        if(delta.isNull("tool_calls"))return;
        JSONArray list=delta.getJSONArray("tool_calls");
        for(int i=0;i<list.length();i++){
            JSONObject chunk=list.getJSONObject(i);
            int slot=index(chunk,"index");
            JSONObject entry=calls.get(slot);
            if(entry==null){
                entry=new JSONObject().put("function",new JSONObject());
                calls.put(slot,entry);
            }
            bind(entry,"id",chunk.opt("id"));bind(entry,"type",chunk.opt("type"));
            if(!chunk.isNull("function")){
                JSONObject fn=entry.getJSONObject("function"),change=chunk.getJSONObject("function");
                bind(fn,"name",change.opt("name"));
                if(!change.isNull("arguments"))append(fn,"arguments",change.get("arguments"));
            }
        }
    }
    private static void claudeDelta(JSONObject block,JSONObject delta,StringBuilder args)throws JSONException{
        String kind=string(delta.opt("type")),type=string(block.opt("type"));
        if("tool_use".equals(type)&&"input_json_delta".equals(kind))args.append(string(delta.opt("partial_json")));
        else if("thinking".equals(type)&&"thinking_delta".equals(kind))append(block,"thinking",delta.opt("thinking"));
        else if("thinking".equals(type)&&"signature_delta".equals(kind))append(block,"signature",delta.opt("signature"));
        else if("text".equals(type)&&"text_delta".equals(kind))append(block,"text",delta.opt("text"));
        else if("text".equals(type)&&"citations_delta".equals(kind)){
            JSONArray citations=block.has("citations")?block.getJSONArray("citations"):new JSONArray();
            block.put("citations",citations.put(delta.getJSONObject("citation")));
        }else throw new JSONException("Unsupported block delta");
    }

    // CustomerFrames already verified the stream terminator, model, response id and finish reason.
    private void stream(byte[] raw)throws Exception{
        Map<Integer,JSONObject> calls=new TreeMap<>();
        JSONObject message=new JSONObject(),open=null;
        boolean terminal=false,finished=false,done=false;
        StringBuilder data=new StringBuilder(),args=new StringBuilder();
        try(BufferedReader reader=new BufferedReader(new InputStreamReader(
                new ByteArrayInputStream(raw),StandardCharsets.UTF_8.newDecoder()))){
            for(String line;(line=reader.readLine())!=null;){
                if(line.startsWith("data:")||line.equals("data")){
                    if(data.length()!=0)data.append('\n');
                    if(line.length()>5)data.append(line.substring(line.startsWith("data: ")?6:5));
                    continue;
                }
                if(!line.isEmpty()||data.length()==0)continue;
                String event=data.toString();data.setLength(0);
                if("[DONE]".equals(event)){
                    require(!done&&(profile.protocol==Protocol.CHAT||profile.protocol==Protocol.GEMINI?finished:terminal));
                    done=true;
                    terminal=true;continue;
                }
                require(!terminal);
                JSONObject doc=new JSONObject(event);
                String type=doc.optString("type","");
                require(doc.isNull("error")&&!"error".equals(type));
                switch(profile.protocol){
                    case CHAT:
                        JSONArray choices=doc.getJSONArray("choices");
                        if(choices.length()==0)break; // Usage-only trailer.
                        require(!finished&&choices.length()==1);
                        JSONObject choice=choices.getJSONObject(0);
                        if(choice.has("index"))require(index(choice,"index")==0);
                        chatDelta(doc,message,calls);
                        if(!choice.isNull("finish_reason")){
                            require("tool_calls".equals(choice.opt("finish_reason")));
                            finished=true;
                        }
                        break;
                    case RESPONSES:
                        // The complete output holds every item, including encrypted reasoning.
                        require(!"response.incomplete".equals(type)&&!"response.failed".equals(type)
                            &&!"response.cancelled".equals(type));
                        if("response.completed".equals(type)){
                            finishResponses(doc.getJSONObject("response"),calls);
                            terminal=true;
                        }
                        else responseFragment(doc,type,calls);
                        break;
                    case CLAUDE:
                        if("content_block_start".equals(type)){
                            require(!finished&&open==null&&index(doc,"index")==output.length());
                            open=doc.getJSONObject("content_block");args.setLength(0);
                        }else if("content_block_delta".equals(type)){
                            require(open!=null&&index(doc,"index")==output.length());
                            claudeDelta(open,doc.getJSONObject("delta"),args);
                        }else if("content_block_stop".equals(type)){
                            require(open!=null&&index(doc,"index")==output.length());
                            if(args.length()!=0)emptyArgs(args.toString());
                            claude(open);open=null;
                        }else if("message_delta".equals(type)){
                            JSONObject delta=doc.getJSONObject("delta");
                            if(!delta.isNull("stop_reason")){
                                require(open==null&&!finished&&"tool_use".equals(delta.opt("stop_reason")));
                                finished=true;
                            }
                        }else if("message_stop".equals(type)){
                            require(finished&&open==null);
                            terminal=true;
                        }
                        break;
                    case GEMINI:
                        JSONArray candidates=doc.optJSONArray("candidates");
                        if(candidates!=null&&candidates.length()!=0){
                            require(!finished);
                            JSONObject candidate=candidates.getJSONObject(0);
                            if(candidate.has("index"))require(index(candidate,"index")==0);
                            if(!candidate.isNull("finishReason")){
                                require("STOP".equals(candidate.opt("finishReason")));
                                finished=true;
                            }
                        }
                        gemini(doc);break;
                }
            }
        }
        require(data.length()==0&&(profile.protocol==Protocol.GEMINI?finished:terminal));
        if(profile.protocol==Protocol.CHAT){
            JSONArray list=new JSONArray();
            for(Map.Entry<Integer,JSONObject> call:calls.entrySet()){
                require(call.getKey()==list.length());list.put(call.getValue());
            }
            if(!message.has("content"))message.put("content",JSONObject.NULL);
            chat(message.put("tool_calls",list));
        }
    }

    // A resumed history may predate the in-memory seen set. Only inspect protocol
    // fields, never IDs quoted inside user text or a tool's returned document.
    private void checkHistory(JSONArray history)throws JSONException{
        Set<String> current=new HashSet<>(ids);
        current.remove(null); // Gemini can correlate unnamed calls by position.
        if(current.isEmpty())return;
        for(int i=0;i<history.length();i++){
            JSONObject row=history.optJSONObject(i);
            if(row==null)continue;
            if(profile.protocol==Protocol.RESPONSES){
                require(!current.contains(row.opt("call_id")));
                continue;
            }
            if(profile.protocol==Protocol.CHAT)require(!current.contains(row.opt("tool_call_id")));
            JSONArray parts=row.optJSONArray(profile.protocol==Protocol.CHAT?"tool_calls":
                profile.protocol==Protocol.GEMINI?"parts":"content");
            if(parts==null)continue;
            for(int j=0;j<parts.length();j++){
                JSONObject part=parts.optJSONObject(j);
                if(part==null)continue;
                if(profile.protocol==Protocol.GEMINI){
                    JSONObject fn=part.optJSONObject("functionCall");
                    if(fn==null)fn=part.optJSONObject("functionResponse");
                    if(fn!=null)require(!current.contains(fn.opt("id")));
                }else if(profile.protocol==Protocol.CHAT||"tool_use".equals(part.opt("type")))
                    require(!current.contains(part.opt("id")));
                else if("tool_result".equals(part.opt("type")))
                    require(!current.contains(part.opt("tool_use_id")));
            }
        }
    }
    synchronized byte[] continueWith(byte[] original,List<String> results)throws Exception{
        require(!consumed&&results!=null&&results.size()==count());
        JSONObject body=packet(profile,original);
        require(declared(profile.protocol,body.getJSONArray("tools")));
        boolean gemini=profile.protocol==Protocol.GEMINI,claude=profile.protocol==Protocol.CLAUDE;
        String key=gemini?"contents":profile.protocol==Protocol.RESPONSES?"input":"messages";
        if(profile.protocol==Protocol.RESPONSES&&body.opt(key) instanceof String){
            body.put(key,new JSONArray().put(new JSONObject().put("role","user").put("content",body.get(key))));
        }
        JSONArray history=body.getJSONArray(key),replies=new JSONArray();
        require(history.length()!=0);
        checkHistory(history);
        if(claude||gemini)history.put(new JSONObject().put("role",gemini?"model":"assistant")
            .put(gemini?"parts":"content",output));
        else for(int i=0;i<output.length();i++)history.put(output.get(i));
        for(int i=0;i<count();i++){
            String id=ids.get(i),text=results.get(i);
            require(text!=null);
            switch(profile.protocol){
                case CHAT:history.put(new JSONObject().put("role","tool").put("tool_call_id",id).put("content",text));break;
                case RESPONSES:history.put(new JSONObject().put("type","function_call_output")
                    .put("call_id",id).put("output",text));break;
                case CLAUDE:replies.put(new JSONObject().put("type","tool_result").put("tool_use_id",id).put("content",text));break;
                case GEMINI:
                    JSONObject response=new JSONObject().put("name",NAME).put("response",new JSONObject().put("output",text));
                    if(id!=null)response.put("id",id);
                    replies.put(new JSONObject().put("functionResponse",response));break;
            }
        }
        if(claude||gemini)history.put(new JSONObject().put("role","user").put(gemini?"parts":"content",replies));
        consumed=true;
        return body.toString().getBytes(StandardCharsets.UTF_8);
    }
}
