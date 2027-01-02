    // This port can only talk to the owner's authorized library. No arbitrary
    // URLs, redirects, cookie reads, browser-supplied identities or file access.
    private void coachLibrary(final android.webkit.WebView caller,final android.webkit.WebMessagePort port,
                              final String ref,final JSONObject message){
        final String path=message.optString("path","");
        final int serial=message.optInt("serial",0);
        if(serial<1||coachGuest||account==null||caller!=coachView||!ref.equals(sessionRef))return;
        final String owner=account;
        final String binding=message.optString("binding","");
        final JSONObject body=message.optJSONObject("body");
        final boolean read=path.matches("(session|state|draft|export)([?][a-zA-Z0-9%_=&.-]{1,220})?");
        if((body==null&&!read)||(body!=null&&!path.matches("preview|commit|discard|repair|note|answer|delete")))return;
        if(!binding.matches("[a-zA-Z0-9%_.!~*'()\\-]{0,2500}"))return;
        network.submit(()->{
            JSONObject answer=coachSend(owner,serial,binding,path,body);
            runOnUiThread(()->{
                if(isDestroyed()||coachView!=caller||!ref.equals(sessionRef)||!owner.equals(account)||port!=exportChannel)return;
                port.postMessage(new android.webkit.WebMessage(answer.toString()));
            });
        });
    }
    private JSONObject coachSend(String owner,int serial,String binding,String path,JSONObject body){
            JSONObject answer=new JSONObject();
            try{
                answer.put("serial",serial);
                URI uri=new URI(ORIGIN+"/holdem/api/"+path);
                HttpsURLConnection c=(HttpsURLConnection)uri.toURL().openConnection();
                try{
                    c.setConnectTimeout(12000);c.setReadTimeout(20000);
                    c.setInstanceFollowRedirects(false);c.setUseCaches(false);
                    c.setRequestProperty("Accept","application/json");c.setRequestProperty("Origin",ORIGIN);
                    c.setRequestProperty("X-Coach","1");c.setRequestProperty("X-Session",binding);
                    for(Map.Entry<String,List<String>> h:cookies.get(uri,java.util.Collections.emptyMap()).entrySet())
                        for(String v:h.getValue())c.addRequestProperty(h.getKey(),v);
                    if(body!=null){
                        byte[] bytes=body.toString().getBytes(StandardCharsets.UTF_8);
                        if(bytes.length>6000000)throw new IOException();
                        c.setRequestMethod("POST");c.setRequestProperty("Content-Type","application/json");
                        c.setDoOutput(true);c.setFixedLengthStreamingMode(bytes.length);
                        try(OutputStream stream=c.getOutputStream()){stream.write(bytes);}
                    }
                    int status=c.getResponseCode();
                    answer.put("status",status);
                    if(status==200||status==400||status==409||status==422){
                        if(c.getContentType()==null||!c.getContentType().startsWith("application/json"))throw new IOException();
                        try(InputStream stream=status==200?c.getInputStream():c.getErrorStream();ByteArrayOutputStream bytes=new ByteArrayOutputStream()){
                            byte[] buffer=new byte[16384];int n;
                            while((n=stream.read(buffer))!=-1){
                                if(bytes.size()+n>24*1024*1024)throw new IOException();
                                bytes.write(buffer,0,n);
                            }
                            JSONObject result=new JSONObject(bytes.toString("UTF-8"));
                            if(path.equals("session")&&!owner.equals(result.optString("user")))throw new SecurityException();
                            answer.put("data",result);
                        }
                    }
                }finally{c.disconnect();}
            }catch(Exception failure){
                try{answer.put("status",failure instanceof SecurityException?401:503);}catch(JSONException ignored){}
            }
        return answer;
    }
