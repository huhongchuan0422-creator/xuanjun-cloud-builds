package com.xuanjun.customer.review;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.io.OutputStream;
import java.net.CookieHandler;
import java.net.Proxy;
import java.net.URI;
import java.net.URLDecoder;
import java.nio.charset.StandardCharsets;
import java.util.Locale;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.BooleanSupplier;
import java.util.function.Consumer;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import javax.net.ssl.HttpsURLConnection;

/** One explicitly submitted call. No worker, retry loop, persistence, cookie jar or tool executor. */
public final class CustomerTransport {
    public enum Protocol { CHAT, RESPONSES, CLAUDE, GEMINI }

    public static final class Profile {
        public final Protocol protocol;
        public final String endpoint, model;
        private final String header, secret, version, workspace;
        private final URI uri;
        private final boolean geminiStream;
        boolean geminiStream(){return geminiStream;}

        public Profile(Protocol protocol,String endpoint,String model,String authHeader,String secret,
                       String anthropicVersion,String anthropicWorkspace){
            if(protocol==null||endpoint==null||blank(model)||!printable(authHeader)||
               !("Authorization".equals(authHeader)||"x-api-key".equals(authHeader)||
                 "x-goog-api-key".equals(authHeader)||"api-key".equals(authHeader)))
                throw new IllegalArgumentException("Invalid customer model profile");
            this.protocol=protocol;this.endpoint=endpoint;this.model=model;
            header=authHeader;this.secret=secret;version=anthropicVersion;workspace=anthropicWorkspace;
            if(secret!=null&&!secret.isEmpty()&&!printable(secret))
                throw new IllegalArgumentException("Invalid customer authorization value");
            if(protocol==Protocol.CLAUDE&&(version==null||!version.matches("[0-9]{4}-[0-9]{2}-[0-9]{2}")||
               workspace!=null&&!workspace.isEmpty()&&!workspace.matches("[A-Za-z0-9_.-]+")))
                throw new IllegalArgumentException("Invalid Messages metadata");
            try{uri=URI.create(endpoint);}
            catch(IllegalArgumentException bad){throw new IllegalArgumentException("Invalid customer address");}
            if(!"https".equalsIgnoreCase(uri.getScheme())||uri.getHost()==null||uri.getRawUserInfo()!=null||
               uri.getRawFragment()!=null||uri.getPort()==0||uri.getPort()>65535||uri.getRawPath().isEmpty()||
               !uri.toASCIIString().equals(endpoint))throw new IllegalArgumentException("Require absolute HTTPS address");
            String alt=null;
            if(uri.getRawQuery()!=null)for(String arg:uri.getRawQuery().split("&")){
                int eq=arg.indexOf('=');
                String key=decode(eq<0?arg:arg.substring(0,eq));
                if(key.toLowerCase(Locale.ROOT).replaceAll("[^a-z0-9]","").matches(
                      ".*(key|token|secret|password|passwd|credential|signature|authorization|session|auth|sig|pwd|cookie|bearer|hmac|jwt|sas|code)$"))
                    throw new IllegalArgumentException("Use a separate authorization header");
                if("alt".equals(key)){
                    if(alt!=null)throw new IllegalArgumentException("Duplicate alt");
                    alt=eq<0?"":decode(arg.substring(eq+1));
                }
            }
            if(protocol==Protocol.GEMINI){
                Matcher route=Pattern.compile("/models/([A-Za-z0-9][A-Za-z0-9_.-]*):(generateContent|streamGenerateContent)\\z")
                    .matcher(uri.getRawPath());
                if(!route.find()||!model.equals(route.group(1)))throw new IllegalArgumentException("Model and path differ");
                geminiStream="streamGenerateContent".equals(route.group(2));
                if(geminiStream?!"sse".equals(alt):alt!=null&&!"json".equals(alt))
                    throw new IllegalArgumentException("Select a matching Gemini response format");
            }else geminiStream=false;
            if(freeEndpoint(uri)&&!freeZone())throw new IllegalArgumentException("Invalid free-zone connection");
        }
        private static String decode(String value){
            try{return URLDecoder.decode(value,"UTF-8");}
            catch(IOException bad){throw new IllegalArgumentException("Invalid URL encoding");}
        }
        private static boolean blank(String s){return s==null||s.trim().isEmpty();}
        private static boolean printable(String s){return s!=null&&s.matches("[!-~]+");}
        private static boolean freeEndpoint(URI uri){
            return "https".equalsIgnoreCase(uri.getScheme())&&"xuanjunai.xin".equalsIgnoreCase(uri.getHost())&&
                (uri.getPort()==-1||uri.getPort()==443)&&uri.getRawQuery()==null&&
                ("/free/v1/chat/completions".equals(uri.getRawPath())||"/free/v1/responses".equals(uri.getRawPath()));
        }
        boolean freeZone(){
            return freeEndpoint(uri)&&"Authorization".equals(header)&&!blank(secret)&&
                (protocol==Protocol.CHAT&&uri.getRawPath().endsWith("/chat/completions")||
                 protocol==Protocol.RESPONSES&&uri.getRawPath().endsWith("/responses"));
        }
        boolean hasClawDirectory(){
            if(freeZone())return true;
            // Exact paths only. Never send a custom API key to a guessed host or another tenant.
            return "claw.xuanjunai.xin".equalsIgnoreCase(uri.getHost())&&
                (uri.getPort()==-1||uri.getPort()==443)&&uri.getRawQuery()==null&&
                "Authorization".equals(header)&&!blank(secret)&&
                ((protocol==Protocol.CHAT&&"/v1/chat/completions".equals(uri.getRawPath()))||
                 (protocol==Protocol.RESPONSES&&"/v1/responses".equals(uri.getRawPath())));
        }
        private void apply(HttpsURLConnection c){
            if(secret!=null&&!secret.isEmpty())
                c.setRequestProperty(header,"Authorization".equals(header)?"Bearer "+secret:secret);
            if(protocol==Protocol.CLAUDE){
                c.setRequestProperty("anthropic-version",version);
                if(workspace!=null&&!workspace.isEmpty())c.setRequestProperty("anthropic-workspace-id",workspace);
            }
        }
    }

    public static final class Usage {
        public final Long input,output,thinking,tool;
        public final long total;
        Usage(long input,long output,long thinking,long tool){
            this.input=input;this.output=output;this.thinking=thinking;this.tool=tool;
            total=Math.addExact(Math.addExact(input,output),Math.addExact(thinking,tool));
        }
        Usage(long total){
            input=null;output=null;thinking=null;tool=null;
            this.total=total;
        }
    }

    public static final class Result {
        public final int status;
        public final byte[] raw;
        public final boolean stream,complete,hasToolCalls,toolComplete;
        public final String text,actualModel,finishReason,providerRequestId;
        public final Usage usage;
        Result(int status,byte[] raw,boolean stream,CustomerFrames frames){
            this(status,raw,stream,frames,null);
        }
        Result(int status,byte[] raw,boolean stream,CustomerFrames frames,String providerRequestId){
            this.status=status;this.raw=raw;this.stream=stream;
            this.providerRequestId=providerRequestId;
            actualModel=frames.model;finishReason=frames.finish;hasToolCalls=frames.tools;
            complete=status>=200&&status<300&&frames.complete();
            toolComplete=status>=200&&status<300&&frames.toolComplete();
            // Partial text is display-only. Only complete replies may enter history.
            text=status>=200&&status<300?frames.replyText():null;
            usage=frames.usage();
        }
    }

    private final Profile profile;
    private final BooleanSupplier current;
    private final AtomicBoolean sent=new AtomicBoolean();
    private volatile boolean cancelled;
    private volatile HttpsURLConnection active;

    public CustomerTransport(Profile profile,BooleanSupplier current){
        if(profile==null||current==null)throw new IllegalArgumentException("An active customer scope is required");
        this.profile=profile;this.current=current;
    }
    public void cancel(){
        cancelled=true;
        HttpsURLConnection c=active;
        if(c!=null)c.disconnect();
    }
    void check()throws InterruptedIOException{
        if(cancelled||Thread.currentThread().isInterrupted()||!current.getAsBoolean())
            throw new InterruptedIOException("Customer request scope ended");
    }
    /** Read-only catalog discovery. Its connection never carries chat, file, or account data. */
    java.util.Set<String> clawModels()throws IOException{
        if(!profile.hasClawDirectory()||CookieHandler.getDefault()!=null||!sent.compareAndSet(false,true))
            throw new IOException("Model directory unavailable");
        check();
        HttpsURLConnection c=(HttpsURLConnection)profile.uri.resolve(profile.freeZone()?"/free/v1/models":"/v1/models").toURL().openConnection(Proxy.NO_PROXY);
        active=c;
        try{
            c.setInstanceFollowRedirects(false);c.setUseCaches(false);
            c.setRequestMethod("GET");c.setRequestProperty("Accept","application/json");
            c.setRequestProperty("Accept-Encoding","identity");
            profile.apply(c);
            check();
            int code=c.getResponseCode();
            check();
            if(code!=200)throw new IOException("Model directory unavailable");
            java.util.Set<String> ids=new java.util.LinkedHashSet<>();
            try(android.util.JsonReader reader=new android.util.JsonReader(
                    new java.io.InputStreamReader(c.getInputStream(),StandardCharsets.UTF_8.newDecoder()))){
                boolean data=false;
                reader.beginObject();
                while(reader.hasNext()){
                    check();
                    if(!"data".equals(reader.nextName())){reader.skipValue();continue;}
                    if(data)throw new IOException("Ambiguous model directory");
                    data=true;
                    reader.beginArray();
                    while(reader.hasNext()){
                        check();
                        reader.beginObject();
                        String id=null;
                        while(reader.hasNext()){
                            if(!"id".equals(reader.nextName())){reader.skipValue();continue;}
                            if(id!=null||reader.peek()!=android.util.JsonToken.STRING)
                                throw new IOException("Invalid model entry");
                            id=reader.nextString();
                        }
                        reader.endObject();
                        if(id!=null&&!id.isEmpty()&&id.equals(id.trim())&&!id.contains(profile.secret)
                                &&id.chars().noneMatch(Character::isISOControl))
                            ids.add(id);
                    }
                    reader.endArray();
                }
                reader.endObject();
                if(!data||reader.peek()!=android.util.JsonToken.END_DOCUMENT)
                    throw new IOException("Invalid model directory");
            }catch(IllegalStateException invalid){throw new IOException("Invalid model directory");}
            check();return ids;
        }finally{active=null;c.disconnect();}
    }
    public Result send(byte[] rawUtf8,Consumer<byte[]> frame)throws IOException{
        return send(rawUtf8,frame,null);
    }
    public Result send(byte[] rawUtf8,Consumer<byte[]> frame,Consumer<String> delta)throws IOException{
        return send(rawUtf8,frame,delta,null);
    }
    static String clawRequestId(URI endpoint,String trace){
        if(trace==null||(!"claw.xuanjunai.xin".equalsIgnoreCase(endpoint.getHost())&&!Profile.freeEndpoint(endpoint)))return null;
        String[] parts=trace.split("-",3);
        return parts.length==3&&!parts[0].isEmpty()&&!parts[1].isEmpty()&&
            parts[2].matches("[A-Za-z0-9][A-Za-z0-9_.-]{0,127}")?parts[2]:null;
    }
    public Result send(byte[] rawUtf8,Consumer<byte[]> frame,Consumer<String> delta,
                       Consumer<String> receipt)throws IOException{
        if(!sent.compareAndSet(false,true))throw new IllegalStateException("Single-use customer request");
        check();
        byte[] body=rawUtf8.clone();
        try{
            boolean stream=CustomerFrames.request(profile,body,profile.geminiStream);
            // A process-wide CookieHandler would also see the customer's response headers.
            if(CookieHandler.getDefault()!=null)throw new IOException("Require a transport without shared cookies");
            HttpsURLConnection c=(HttpsURLConnection)profile.uri.toURL().openConnection(Proxy.NO_PROXY);
            active=c;
            c.setInstanceFollowRedirects(false);c.setUseCaches(false);c.setDoOutput(true);
            c.setRequestMethod("POST");c.setFixedLengthStreamingMode(body.length);
            c.setRequestProperty("Content-Type","application/json; charset=UTF-8");
            c.setRequestProperty("Accept",stream?"text/event-stream":"application/json");
            c.setRequestProperty("Accept-Encoding","identity");
            profile.apply(c);
            check();
            try(OutputStream output=c.getOutputStream()){
                check();output.write(body);
            }
            check();
            int code=c.getResponseCode();
            check();
            String requestId=clawRequestId(profile.uri,c.getHeaderField("X-Cpa-Trace-Id"));
            if(requestId!=null&&receipt!=null)receipt.accept(requestId);
            boolean sse="text/event-stream".equalsIgnoreCase(
                String.valueOf(c.getContentType()).split(";",2)[0].trim());
            boolean ok=code>=200&&code<300;
            CustomerFrames frames=new CustomerFrames(profile,this,ok?frame:null,ok?delta:null);
            ByteArrayOutputStream raw=new ByteArrayOutputStream();
            boolean interrupted=false;
            try(InputStream in=code>=400?c.getErrorStream():c.getInputStream()){
                if(in!=null){
                    byte[] buffer=new byte[8192];
                    while(true){
                        check();
                        int count=in.read(buffer);
                        check();
                        if(count<0)break;
                        raw.write(buffer,0,count);
                        if(sse&&ok)frames.feed(buffer,count);
                    }
                }
            }catch(IOException failure){
                check();
                if(raw.size()==0)throw failure;
                interrupted=true;
            }
            byte[] bytes=raw.toByteArray();
            if(interrupted||c.getContentLengthLong()>bytes.length)frames.interrupt();
            else if(ok)frames.end(sse,bytes);
            check();
            return new Result(code,bytes,sse,frames,requestId);
        }catch(IOException io){
            check();
            throw io;
        }finally{
            java.util.Arrays.fill(body,(byte)0);
            HttpsURLConnection c=active;
            active=null;
            if(c!=null)c.disconnect();
        }
    }
}
