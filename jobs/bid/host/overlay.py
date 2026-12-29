"""Stage the bid entry points on a clean hosted runner before native compilation.

Original public client sources: xuanjun-cloud-builds 6829df51ef530c500de01633420f213c00f094c6.
Run per target on a separate checkout. Use stage()'s returned source in the
original explicit compile list. Include the asset directory in the original
payload / Android assets root, under bid/. No installer or deployment here.
"""
from hashlib import sha1
from pathlib import Path
from shutil import copyfile

HOST = Path(__file__).resolve().parent
GW = 'work/acp-integration/family/shared-modules/xj3/windows/'
EW = 'work/desktop-center-1219/entitlements/enterprise-windows/'
GA = 'work/mobile-shell-1219-next/'
EA = 'work/acp-integration/android/'
FILES = {
    GW+'Applications.cs': '4c9bbfde3d42eb1646f7d4f77275e67fc9468c80',
    GW+'CenterSession.cs': 'da04b6870eb9f4555fc418e7de1515403f06877f',
    EW+'EnterpriseSettings.cs': '85d5cb8d896692bfd857cdc1857d9b33b4faa916',
    EW+'EnterpriseClient.cs': '4a7b8c878b8ca4b858008a8913975655139f9a94',
    GA+'NativeWorkspaceActivity.java': 'd5bed6e2c9ba5a3ce9d986510d957a79fc77146a',
    EA+'MainActivity.java': '2564667d44acc64c42e16508b2ae72b4eda9edf2',
}

def stage(root, target, assets):
    root = Path(root)
    prefix = {'enterprise-android':EA, 'general-android':GA,
              'general-windows':GW, 'enterprise-windows':EW}[target]
    changes = {}
    for name, expected in FILES.items():
        if not name.startswith(prefix):
            continue
        raw = (root/name).read_bytes()
        lf = raw.replace(b'\r\n',b'\n')
        candidates = (raw, lf, lf.replace(b'\n',b'\r\n'))
        if all(sha1(b'blob %d\0'%len(b)+b).hexdigest() != expected for b in candidates):
            raise ValueError('Rebase the bid entry on the reviewed source: '+name)
        changes[name] = raw.decode('utf-8')

    def before(file, anchor, code):
        name = prefix+file
        text = changes[name]
        if text.count(anchor) != 1:
            raise ValueError('Ambiguous bid insertion: '+name+' '+anchor)
        sep = '\r\n' if '\r\n' in text else '\n'
        changes[name] = text.replace(anchor,code.strip('\n').replace('\n',sep)+sep+anchor)

    if prefix == GW:
        before('CenterSession.cs','  readonly CookieContainer jar=', '''
  public void BindBid(HttpWebRequest r){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   r.CookieContainer=jar;
   r.Headers["X-CSRF-Token"]=marketProof;
  }
''')
        before('Applications.cs','    lines.Add((x.kind=="system"?', '''
    if(x.key=="bid"){
     var owner=session;
     var access=view;
     var launch=new Button{Content="智能投标"};
     launch.Click+=(o,e)=>{
      Func<bool> valid=()=>session==owner&&owner.Applications==access&&x.expires>Now()&&currentView=="我的应用";
      if(!valid())return;
      applicationsPanel.Children.Clear();
      var back=new Button{Content="返回我的应用"};
      back.Click+=(a,b)=>DrawApplications();
      applicationsPanel.Children.Add(back);
      applicationsPanel.Children.Add(BidPane.Create(valid,owner.BindBid,"/customer/center"));
     };
     applicationsPanel.Children.Add(launch);
    }
''')
    if prefix == EW:
        # The enterprise application subject identifies an organization-specific
        # binding. The service catalog supplies the separate stable product id.
        before('EnterpriseClient.cs','        public string subject, mode;',
               '        public string product;')
        before('EnterpriseClient.cs','    string bearer;', '''
    public void BindBid(HttpWebRequest r){
        if(String.IsNullOrEmpty(bearer))throw new InvalidOperationException();
        r.Headers["Authorization"]="Bearer "+bearer;
    }
''')
        before('EnterpriseSettings.cs','            string state=app.mode=="buyout"?', '''
            if(app.product=="bid"&&!String.IsNullOrWhiteSpace(app.subject)&&
                (app.active||app.mode=="buyout")){
                var client=enterprise;
                var member=account;
                var launch=CommandButton("智能投标",async ()=>{
                    if(!routeCurrent()||client!=enterprise||member!=account)return;
                    var active=BeginEnterpriseNavigation();
                    var page=AccountPage("智能投标");
                    page.Children.Add(CommandButton("返回我的应用",EnterpriseMyApplications));
                    page.Children.Add(BidPane.Create(()=>active()&&client==enterprise&&member==account,client.BindBid));
                    await System.Threading.Tasks.Task.FromResult(0);
                });
                Add(row,launch,Dock.Right);
            }
''')
    if prefix in (EA,GA):
        file = 'MainActivity.java' if prefix==EA else 'NativeWorkspaceActivity.java'
        before(file,'        super.onActivityResult(request,result,data);','''
        if(request==BidPane.PICK){
            if(bidPane!=null)bidPane.picked(result,data);
            return;
        }
''')
        before(file,'    @Override protected void onActivityResult(int request,int result,android.content.Intent data){',
               '    private BidPane bidPane;')
        if prefix==EA:
            before(file,'        if(activeLink!=null)activeLink.revoke();', '''
        if(bidPane!=null){bidPane.close();bidPane=null;}
''')
            before(file,'                label(app.getString("name")+" · "+state,17);','''
                if("bid".equals(app.opt("product"))&&app.opt("subject") instanceof String&&
                    !app.optString("subject").trim().isEmpty()&&
                    (app.optBoolean("active")||"buyout".equals(app.optString("mode")))){
                    final String grant=token;
                    buttonCopy("智能投标",v->{
                        if(guest||grant==null||!grant.equals(token))return;
                        page("智能投标");
                        int opened=epoch;
                        buttonCopy("返回我的应用",b->myApplications());
                        bidPane=new BidPane(this,()->epoch==opened&&grant.equals(token)&&!guest,"",
                            c->c.setRequestProperty("Authorization","Bearer "+grant));
                        panel.addView(bidPane.view(),-1,dp(640));
                    });
                }
''')
        else:
            before(file,'    private void leaveView(){','''
    private void offerBid(){
        RequestScope scope=new RequestScope();
        if(scope.csrf==null||scope.member==null)return;
        LinearLayout parent=content;
        network.submit(()->{
            try{
                JSONObject ctx=http(scope,"bid/context",new JSONObject());
                if(ctx.optString("project").isEmpty())return;
                runOnUiThread(()->{
                    if(!scope.live()||content!=parent)return;
                    android.widget.Button launch=new android.widget.Button(this);
                    launch.setText("智能投标");
                    launch.setOnClickListener(v->{
                        if(!scope.live()||content!=parent||bidPane!=null)return;
                        bidPane=new BidPane(this,scope::live,"/customer/center",c->{
                            java.util.List<String> values=scope.jar.get(c.getURL().toURI(),java.util.Collections.emptyMap()).get("Cookie");
                            if(values==null||values.isEmpty())throw new IOException();
                            c.setRequestProperty("Cookie",String.join("; ",values));
                            c.setRequestProperty("X-CSRF-Token",scope.csrf);
                        });
                        parent.addView(bidPane.view(),-1,dp(640));
                        launch.setEnabled(false);
                    });
                    parent.addView(launch);
                });
            }catch(Exception unavailable){/* No unverified entitlement. */}
        });
    }
''')
            before(file,'        generation++;','        if(bidPane!=null){bidPane.close();bidPane=null;}')
            before(file,'            if(("wallet".equals(route)||"orders".equals(route))&&pending!=null&&pending.current()!=null){',
                   '            if("apps".equals(route)||"empty-apps".equals(route))offerBid();')

    android = prefix in (EA,GA)
    pane = 'BidPane.java' if android else 'BidPane.cs'
    code = (HOST/pane).read_text(encoding='utf-8')
    if prefix==GA:
        code=code.replace('package com.xuanjun.enterprise;', 'package com.xuanjun.customer.review;')
    path = root/prefix/pane
    if path.exists():
        raise FileExistsError(path)
    changes[prefix+pane]=code
    for asset in ('bid.js','bid.css','host/screen.html','host/screen.js','host/entry.js'):
        out = Path(assets)/'bid'/asset
        out.parent.mkdir(parents=True,exist_ok=True)
        # Canonical web resources across native runners and service archive.
        out.write_bytes((HOST.parent/asset).read_bytes().replace(b'\r\n', b'\n'))
    for name,text in changes.items():
        (root/name).write_bytes(text.encode('utf-8'))
    return path
