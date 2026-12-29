using System;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class AcpSession : IDisposable {
    readonly Process agent;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly string directory;
    int serial;
    string sessionId;
    const string BinaryHash = "9074F7C8B278BBDF771215BC3C2816686FEB3AA155AD165F62BB8010C314DA33";

    public AcpSession(string scope, string accessToken) {
        var exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-ai","acp","codex-acp.exe");
        string key;
        using(var hash=SHA256.Create()) {
            using(var file=File.OpenRead(exe))
                if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=BinaryHash)
                    throw new InvalidDataException("ACP runtime mismatch");
            key=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(scope))).Replace("-","");
        }
        var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                              "XuanjunNative","ACP",key);
        directory=Directory.CreateDirectory(Path.Combine(home,"work")).FullName;
        var start=new ProcessStartInfo(exe) {
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=directory,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8
        };
        start.EnvironmentVariables.Clear();
        foreach(string name in new[]{"SystemRoot","WINDIR","TEMP","TMP","COMSPEC"})
            start.EnvironmentVariables[name]=Environment.GetEnvironmentVariable(name);
        start.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
        start.EnvironmentVariables["CODEX_HOME"]=home;
        start.EnvironmentVariables["HOME"]=home;
        start.EnvironmentVariables["USERPROFILE"]=home;
        if(!String.IsNullOrEmpty(accessToken))start.EnvironmentVariables["CODEX_API_KEY"]=accessToken;
        agent=Process.Start(start);
        agent.BeginErrorReadLine();
    }
    void Write(object message) {
        byte[] data=Encoding.UTF8.GetBytes(json.Serialize(message)+"\n");
        agent.StandardInput.BaseStream.Write(data,0,data.Length);
        agent.StandardInput.BaseStream.Flush();
    }
    async Task<Dictionary<string,object>> Request(string method,object parameters,Action<string> output) {
        int id=++serial;
        Write(new{jsonrpc="2.0",id,method,@params=parameters});
        while(true) {
            var read=agent.StandardOutput.ReadLineAsync();
            if(await Task.WhenAny(read,Task.Delay(method=="session/prompt"?120000:15000))!=read)
                throw new TimeoutException();
            var line=await read;
            if(line==null)throw new EndOfStreamException();
            var reply=json.Deserialize<Dictionary<string,object>>(line);
            if(reply.ContainsKey("method")) {
                if(reply.ContainsKey("id")) {
                    Write(new{jsonrpc="2.0",id=reply["id"],error=new{code=-32601,message="Client operation unavailable"}});
                } else if((string)reply["method"]=="session/update" && output!=null) {
                    var data=(Dictionary<string,object>)reply["params"];
                    if((string)data["sessionId"]!=sessionId)continue;
                    var update=(Dictionary<string,object>)data["update"];
                    if((string)update["sessionUpdate"]!="agent_message_chunk")continue;
                    var content=(Dictionary<string,object>)update["content"];
                    if((string)content["type"]=="text")output((string)content["text"]);
                }
                continue;
            }
            if(!reply.ContainsKey("id")||!Equals(reply["id"],id))throw new InvalidDataException();
            if(reply.ContainsKey("error")) {
                var error=(Dictionary<string,object>)reply["error"];
                if(Equals(error["code"],-32000))throw new UnauthorizedAccessException();
                throw new InvalidOperationException("ACP request failed");
            }
            return (Dictionary<string,object>)reply["result"];
        }
    }
    public async Task Initialize() {
        var response=await Request("initialize",new{protocolVersion=1,clientCapabilities=new{}},null);
        var info=(Dictionary<string,object>)response["agentInfo"];
        if(!Equals(response["protocolVersion"],1)||!Equals(info["name"],"codex-acp")||!Equals(info["version"],"0.16.0"))
            throw new InvalidDataException();
    }
    public async Task<string> Open(string previous) {
        if(String.IsNullOrEmpty(previous)){
            var reply=await Request("session/new",new{cwd=directory,mcpServers=new object[0]},null);
            sessionId=(string)reply["sessionId"];
        } else {
            await Request("session/load",new{cwd=directory,sessionId=previous,mcpServers=new object[0]},null);
            sessionId=previous;
        }
        if(String.IsNullOrWhiteSpace(sessionId))throw new InvalidDataException();
        return sessionId;
    }
    public async Task Prompt(string text,Action<string> output) {
        if(sessionId==null)throw new InvalidOperationException();
        await Request("session/prompt",new{sessionId,prompt=new[]{new{type="text",text}}},output);
    }
    public void Dispose(){
        try { if(!agent.HasExited)agent.Kill(); }
        catch(InvalidOperationException){}
        finally {agent.Dispose();}
    }
    public static async Task Probe(){
        using(var client=new AcpSession("installed-check",null)){
            await client.Initialize();
            try { await client.Open(null); }
            catch(UnauthorizedAccessException){return;}
            throw new InvalidOperationException("Unexpected inherited authentication");
        }
    }
}

partial class Workspace {
    Button AcpCheckButton(){
        var button=Btn("检查 ACP 连接",()=>{});
        button.Click+=async(sender,args)=>{
            button.IsEnabled=false;
            try{
                await AcpSession.Probe();
                button.Content="ACP 已就绪 · 等待授权";
            }catch(Exception){button.Content="ACP 检查失败，点击重试";}
            finally{button.IsEnabled=true;}
        };
        return button;
    }
}
