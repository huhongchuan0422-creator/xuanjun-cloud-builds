using System;
using System.Text;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;

// Include in both Windows builds with WebView2.Wpf and WebView2.Core.
internal static class BidPane {
    const string Start="https://bid.invalid/host/screen.html";
    const string Origin="https://xuanjunai.xin";
    static readonly Regex PathRule=new Regex(@"\A/api/bid/[A-Za-z][A-Za-z0-9_.-]{0,63}\z");
    internal static WebView2 Create(Func<bool> valid,Action<HttpWebRequest> bind,string prefix=""){
        var view=new WebView2{Height=650};
        var live=true;
        var pending=new HashSet<HttpWebRequest>();
        view.Unloaded+=(o,e)=>{
            live=false;
            foreach(var request in pending)request.Abort();
            view.Dispose();
        };
        bool entered=false;
        view.Loaded+=async(o,e)=>{
            if(entered||!live||!valid())return;
            entered=true;
            try {
                var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Xuanjun","BidWebView",System.Diagnostics.Process.GetCurrentProcess().ProcessName);
                var env=await CoreWebView2Environment.CreateAsync(null,cache);
                if(!live||!valid())return;
                await view.EnsureCoreWebView2Async(env);
                if(!live||!valid())return;
                var core=view.CoreWebView2;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.SetVirtualHostNameToFolderMapping("bid.invalid",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bid"),CoreWebView2HostResourceAccessKind.Deny);
                core.NavigationStarting+=(a,n)=>{n.Cancel=n.Uri!=Start||!live||!valid();};
                core.NewWindowRequested+=(a,n)=>{n.Handled=true;};
                core.PermissionRequested+=(a,n)=>{n.State=CoreWebView2PermissionState.Deny;};
                core.WebMessageReceived+=async(a,m)=>{
                    if(!live||!valid()||m.Source!=Start||core.Source!=Start)return;
                    var json=new JavaScriptSerializer{MaxJsonLength=50000000};
                    HttpWebRequest req=null;
                    int id=0,status=503;
                    object body=null;
                    try {
                        var input=json.Deserialize<Dictionary<string,object>>(m.TryGetWebMessageAsString());
                        id=(int)input["id"];
                        var path=(string)input["path"];
                        if(!PathRule.IsMatch(path)||id<1)return;
                        req=(HttpWebRequest)WebRequest.Create(Origin+prefix+path);
                        req.Method="POST";req.AllowAutoRedirect=false;
                        req.ContentType="application/json";
                        req.Headers["Origin"]=Origin;
                        bind(req);
                        pending.Add(req);
                        var bytes=Encoding.UTF8.GetBytes(json.Serialize(input["data"]));
                        req.ContentLength=bytes.Length;
                        using(var stream=await req.GetRequestStreamAsync()){
                            if(!live||!valid()){req.Abort();return;}
                            await stream.WriteAsync(bytes,0,bytes.Length);
                        }
                        HttpWebResponse response;
                        try {response=(HttpWebResponse)await req.GetResponseAsync();}
                        catch(WebException ex){response=ex.Response as HttpWebResponse;if(response==null)throw;}
                        using(response){
                            if(!response.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8))
                                body=json.DeserializeObject(await reader.ReadToEndAsync());
                            status=(int)response.StatusCode;
                        }
                    }catch{status=503;}
                    finally{if(req!=null)pending.Remove(req);}
                    if(live&&valid()&&core.Source==Start&&id>0)
                        core.PostWebMessageAsJson(json.Serialize(new{id,status,body}));
                };
                core.Navigate(Start);
            }catch{
                if(live&&valid())System.Windows.MessageBox.Show("无法打开投标视图，请检查客户端更新。");
            }
        };
        return view;
    }
}
