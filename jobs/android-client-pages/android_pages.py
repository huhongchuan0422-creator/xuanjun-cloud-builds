"""Use the package's existing Android controls on the fresh disconnected emulator."""
import time,subprocess,re,struct,hashlib,json,xml.etree.ElementTree as ET

def require_geometry(device,width,height=844):
    # wm size returns before the compositor has applied the new viewport.
    device("shell","wm","size",f"{width}x{height}",timeout=16)
    ready=0
    samples=[]
    end=time.monotonic()+35
    while time.monotonic()<end:
        raw=device("exec-out","screencap","-p",stdout=subprocess.PIPE,timeout=15).stdout
        if not raw.startswith(b"\x89PNG\r\n\x1a\n") or raw[12:16]!=b"IHDR":raise RuntimeError("Invalid display frame")
        actual=(int.from_bytes(raw[16:20],"big"),int.from_bytes(raw[20:24],"big"))
        samples.append(actual)
        ready=ready+1 if actual==(width,height) else 0
        if ready==2:return samples
        time.sleep(.22)
    raise RuntimeError("Display size was not stable")

def require_clean_emulator(shell,app):
    user=shell("am","get-current-user").strip()
    if user!="0":raise RuntimeError("Need disposable primary user")
    lines=shell("pm","list","packages","--user","0").splitlines()
    if not lines or any(not re.fullmatch(r"package:[A-Za-z0-9_.]+",row.strip()) for row in lines):
        raise RuntimeError("Package list unavailable")
    packages={row.strip()[8:] for row in lines}
    if "android" not in packages:raise RuntimeError("Incomplete package inventory")
    if app in packages:raise RuntimeError("Preexisting install")

def describe_failure(error):
    import traceback
    frames=traceback.extract_tb(error.__traceback__,limit=-4)
    return dict(reason=type(error).__name__,origin=[(f.name,f.lineno) for f in frames])

def record_attempt(journal,errors,name,step,*args):
    journal[name]={"state":"incomplete"}
    try:
        step(*args)
    except (RuntimeError,ValueError,subprocess.SubprocessError,ET.ParseError,TypeError,KeyError,IndexError,AttributeError) as error:
        errors.append(name)
        journal[name].update(describe_failure(error))
        print("GAP_ORIGIN",name,journal[name]["origin"])
        print("UI_GAP",name,type(error).__name__,str(error)[:95] if isinstance(error,RuntimeError) else "")
    else:
        journal[name]["state"]="recorded"
        for data in journal.values():
            if data.get("case")==name:data["caseState"]="recorded"

def validate_failure_reporting():
    # A failed step must not attach later frames to the failed case or block the next route.
    journal,errors={},[]
    def broken():
        journal["partial"]={"case":"broken","caseState":"incomplete"}
        raise RuntimeError("intentional offline negative control")
    import contextlib,io
    with contextlib.redirect_stdout(io.StringIO()):
        record_attempt(journal,errors,"broken",broken)
        record_attempt(journal,errors,"following",lambda:None)
    if (errors!=["broken"] or journal["broken"]["reason"]!="RuntimeError" or
        journal["broken"]["origin"][-1][0]!="broken" or journal["partial"]["caseState"]!="incomplete" or
        journal["following"]["state"]!="recorded"):
        raise AssertionError("Original failure not retained")
    print("FAILURE_REPORTING partial=incomplete following=recorded")

def capture(device,spec,out,apk):
    app=spec["pkg"]
    import os
    if os.getenv("RUNNER_ENVIRONMENT")!="github-hosted":raise RuntimeError("Disposable emulator only")
    review=spec["review"]
    general=app=="com.xuanjun.customer.nativeqa"
    def call(*args):
        return device(*args,stdout=subprocess.PIPE,timeout=28).stdout
    def shell(*args):
        return call("shell",*args).decode("utf-8","replace")
    if shell("settings","get","global","airplane_mode_on").strip()!="1":raise RuntimeError("Need isolated emulator")
    require_geometry(device,390)
    base=shell("pm","path",app).strip()
    if not re.fullmatch(r"package:/data/app/[a-zA-Z0-9+/=_~.-]+/base\.apk",base):raise RuntimeError("Missing unique installed APK")
    if shell("sha256sum",base[8:]).split()[0]!=spec["sha256"]:raise RuntimeError("Installed APK identity mismatch")
    def open_app(cls,key=None):
        args=["am","start","-W","-S","-n",app+"/"+cls]
        if key:args+=["--es","page",key]
        result=shell(*args)
        if "Status: ok" not in result:raise RuntimeError("Could not enter requested activity")
        time.sleep(1.1)
    def focused(cls):
        # Only acquire the selected package in the clean emulator. No system UI, keyboard or external app.
        for _ in range(8):
            w=shell("dumpsys","window")
            full=app+"/"+cls
            short=app+"/."+cls[len(app)+1:] if cls.startswith(app+".") else full
            if any("mCurrentFocus=" in line and (full in line or short in line) for line in w.splitlines()):return
            time.sleep(.3)
        raise RuntimeError("Requested activity not in front")
    def dump():
        if "dumped to" not in shell("uiautomator","dump","/sdcard/ui-check.xml"):
            raise RuntimeError("Fresh UI tree unavailable")
        return ET.fromstring(call("exec-out","cat","/sdcard/ui-check.xml"))
    def actionable(label):
        for n in dump().iter("node"):
            if n.get("package")!=app:continue
            if label not in (n.get("text"),n.get("content-desc")):continue
            box=list(map(int,re.findall(r"\d+",n.get("bounds",""))))
            if len(box)==4 and n.get("enabled")=="true" and n.get("clickable")=="true":return box
        raise RuntimeError("Missing enabled account navigation link")
    journal={}
    active_case=None
    def photo(key,cls,mode,width=390,since=None):
        focused(cls)
        start=time.monotonic()
        data=call("exec-out","screencap","-p")
        end=time.monotonic()
        focused(cls)
        if not data.startswith(b"\x89PNG") or struct.unpack(">II",data[16:24])!=(width,844):raise RuntimeError("Unexpected frame")
        name=key+".png"
        (out/name).write_bytes(data)
        journal[key]=dict(frame=name,activity=cls,entry=mode,sha256=hashlib.sha256(data).hexdigest())
        if since is not None:
            journal[key]["afterTapMs"]=[round((point-since)*1000) for point in (start,end)]
        if active_case is not None:
            journal[key].update(case=active_case,caseState="incomplete")
        report()
    def report():
        (out/"routes.json").write_text(json.dumps(journal,ensure_ascii=False,indent=2),encoding="utf8")
    def capture_selection(route,width):
        # Only the existing disconnected QA activity, first checkbox and return. No invite button.
        require_geometry(device,width)
        open_app(review,route)
        key=f"{route}-{width}"
        def first():
            focused(review)
            boxes=[n for n in dump().iter("node") if n.get("package")==app and
                   n.get("class")=="android.widget.CheckBox" and n.get("checkable")=="true" and
                   n.get("enabled")=="true" and n.get("clickable")=="true"]
            if not boxes:raise RuntimeError("No visible checkbox")
            return boxes[0]
        initial=first()
        if initial.get("checked")!="false":raise RuntimeError("Preselected item")
        bounds=initial.get("bounds","")
        x,y,r,b=map(int,re.findall(r"\d+",bounds))
        if x>=r or y>=b or r>width or b>844:raise RuntimeError("Checkbox clipped")
        photo(key+"-before",review,"unchecked, before tap",width)
        for state in ("true","false"):
            current=first()
            if current.get("bounds")!=bounds or current.get("checked")==state:raise RuntimeError("State changed before touch")
            focused(review)
            shell("input","tap",(r+x)//2,(b+y)//2)
            tapped=time.monotonic()
            if state=="true":photo(key+"-first",review,"first available frame, see tap timing",width,tapped)
            time.sleep(max(0,1-(time.monotonic()-tapped)))
            photo(key+"-checked-"+state,review,"offline checkbox, settled",width,tapped)
            result=first()
            if result.get("bounds")!=bounds or result.get("checked")!=state:raise RuntimeError("Unexpected state")
        activate("返回",width)
        time.sleep(.75)
        photo(key+"-return",review,"returned after deselecting, no call or invite",width)
        nodes=screen_nodes()
        if route=="meeting-invite":
            if not any(n.get("text")=="开始预览通话" for n in nodes):
                raise RuntimeError("Missing preview meeting after leaving selection")
            journal[key+"-return"]["meetingType"]="offline-preview-only"
        elif any(n.get("class")=="android.widget.CheckBox" for n in nodes):
            raise RuntimeError("Still showing participant selection")
    def share_selection(route,width,tab_label):
        require_geometry(device,width)
        open_app(review,route)
        name=route+"-"+str(width)
        photo(name+"-top",review,"offline sample, tab entry",width)
        def tab(text,selected):
            focused(review)
            matches=[n for n in dump().iter("node") if n.get("package")==app and
                     n.get("content-desc")==text and n.get("clickable")=="true" and n.get("enabled")=="true"]
            if len(matches)!=1 or matches[0].get("selected")!=selected:
                print("TAB_CHECK",name,text,selected,[(node.get("selected"),node.get("bounds")) for node in matches])
                raise RuntimeError("Missing or incorrect shared tab")
            x,y,r,b=map(int,re.findall(r"\d+",matches[0].get("bounds","")))
            if x>=r or y>=b or r>width or b>=320:raise RuntimeError("Tab clipped")
            return (x+r)//2,(y+b)//2
        def box(n):
            x,y,r,b=map(int,re.findall(r"-?\d+",n.get("bounds","")))
            if x<0 or x>=r or r>width or y<0 or y>=b or b>844:raise RuntimeError("Invalid bounds")
            return x,y,r,b
        from scroll_metrics import complete_item,displacement,scroll_result,return_checks
        if not re.search(r"(?:Physical|Override) density: 160\s*$",shell("wm","density").strip()):raise RuntimeError("Wrong screen density")
        def sample():
            focused(review)
            nodes=[n for n in dump().iter("node") if n.get("package")==app]
            sc=[n for n in nodes if n.get("class")=="android.widget.ScrollView"]
            if len(sc)!=1:raise RuntimeError("No unique sharing viewport")
            keys={"推荐收益","新人权益","生态权益值","邀请好友","明细","找问题，领奖励"}
            buttons=[n for n in sc[0].iter("node") if n.get("content-desc") in keys and n.get("clickable")=="true"]
            if {n.get("content-desc") for n in buttons}!=keys:
                print("TAB_MISSING",name,sorted(keys-{n.get("content-desc") for n in buttons}))
                raise RuntimeError("Pinned tabs unavailable")
            if [n.get("content-desc") for n in buttons if n.get("selected")=="true"]!=[tab_label]:
                raise RuntimeError("Lost selected tab")
            top=max(box(n)[3] for n in buttons)
            bottom=box(sc[0])[3]
            rows=[(n.get("text"),box(n)) for n in sc[0].iter("node")
                  if n.get("class")=="android.widget.TextView" and n.get("text") and n.get("bounds")!="[0,0][0,0]"]
            rows=[(t,b) for t,b in rows if b[3]>top and b[1]<bottom]
            if not rows:raise RuntimeError("No content below tabs")
            title,label,end=(("chen***@example.com","抵扣券奖励","未获券") if route=="invite"
                             else ("推荐奖励 · +1 ECV","关联记录","示例推荐 01"))
            item=complete_item(rows,(title,label,end),top,bottom,screen_dp=width)
            digest=hashlib.sha256(json.dumps(rows,ensure_ascii=False).encode()).hexdigest()
            return dict(rowsSha256=digest,rows=len(rows),contentTop=top,contentBottom=bottom,
                        scrollable=sc[0].get("scrollable")=="true",**item),rows
        first,previous_rows=sample()
        last=first
        journal[name+"-top"]["geometry"]=first
        print("SCROLL_BEGIN",name,first)
        stable=0
        moved=False
        distances=[]
        for attempt in range(1,11):
            focused(review)
            shell("input","swipe",width//2,672,width//2,277,450)
            time.sleep(.85)
            now,visible=sample()
            distances.append(displacement(previous_rows,visible,now["contentTop"],now["contentBottom"]))
            previous_rows=visible
            stable=stable+1 if now==last else 0
            moved=moved or now!=first
            last=now
            if stable>=2 and now["completeLastRow"]:break
        endkey=name+"-after-scroll"
        photo(endkey,review,"after swipes, see measured movement and final item",width)
        journal[endkey].update(geometry=last,swipes=attempt,stableSwipes=stable,visibleRowsChanged=moved,
                               fullyVisibleAtEntry=first["completeLastRow"],
                               actualScroll=moved and first!=last,measuredOffsetsPx=distances)
        position,failures=scroll_result(first,last,stable,moved)
        print("SCROLL_END",name,last,position,stable,distances)
        journal[endkey]["position"]=position
        report()
        # There is no row detail on these three lists. Check back-stack restoration separately
        # from tab changes, which intentionally reset scrollTop in the approved design.
        focused(review)
        settings=[n for n in dump().iter("node") if n.get("package")==app and n.get("content-desc")=="设置"
                  and n.get("enabled")=="true" and n.get("clickable")=="true" and n.get("selected")!="true"]
        if len(settings)!=1:raise RuntimeError("Missing bottom settings")
        x,y,r,b=box(settings[0])
        if y<last["contentBottom"]:raise RuntimeError("Unexpected bottom navigation")
        focused(review)
        shell("input","tap",(x+r)//2,(y+b)//2)
        time.sleep(.85)
        focused(review)
        if not any(n.get("package")==app and n.get("content-desc")=="设置" and n.get("selected")=="true"
                   for n in dump().iter("node")):raise RuntimeError("Settings did not open")
        photo(name+"-settings",review,"bottom settings before system Back",width)
        focused(review)
        shell("input","keyevent","KEYCODE_BACK")
        time.sleep(.85)
        returned,_=sample()
        photo(name+"-back",review,"system Back from settings",width)
        journal[name+"-back"].update(geometry=returned,sameAsBeforeLeaving=returned==last)
        report()
        for label in ("推荐收益",tab_label):
            x,y=tab(label,"false")
            focused(review)
            shell("input","tap",x,y)
            time.sleep(.85)
            tab(label,"true")
        reset,_=sample()
        photo(name+"-returned",review,"tab switch deliberately resets to top",width)
        journal[name+"-returned"].update(geometry=reset,sameAsEntry=reset==first,sameAsEnd=reset==last)
        checks=return_checks(first,last,returned,reset)
        if not checks["backPosition"]:failures.append("back-offset")
        if not checks["tabAtTop"]:failures.append("tab-reset")
        if failures:
            journal[name]["issues"]=failures
            raise RuntimeError("Incomplete navigation")
    def screen_nodes():
        focused(review)
        return [n for n in dump().iter("node") if n.get("package")==app]
    def bounds(n,width):
        data=tuple(map(int,re.findall(r"-?\d+",n.get("bounds",""))))
        if len(data)!=4:raise RuntimeError("No visible bounds")
        x,y,r,b=data
        if x<0 or y<0 or x>=r or y>=b or r>width or b>844:raise RuntimeError("Outside viewport")
        return data
    def activate(label,width):
        # Acquire coordinates again after every change in layout. Only use known
        # controls of the offline review activity, never the authenticated host.
        allowed={"仅授权看屏","授权点击和输入","停止协助","返回","看屏协助","企业专属抵扣券 · 抵扣规则"}
        if label not in allowed:raise ValueError("Outside offline review")
        nodes=screen_nodes()
        matches=[node for node in nodes if label in (node.get("text"),node.get("content-desc"))]
        candidates=[n for n in nodes if n.get("enabled")=="true" and n.get("clickable")=="true"
                    and any(c in matches for c in n.iter("node"))]
        if len(candidates)!=1:raise RuntimeError("Ambiguous control: "+label)
        x,y,r,b=bounds(candidates[0],width)
        if r-x<12 or b-y<12:raise RuntimeError("Clipped target")
        focused(review)
        shell("input","tap",(x+r)//2,(y+b)//2)
        return time.monotonic(),[x,y,r,b]
    def check_assist(width):
        require_geometry(device,width)
        open_app(review,"chat")
        name="screen-assist-"+str(width)
        def current():
            messages={"预览 · 仅看屏","预览 · 看屏及操作","已停止协助"}
            return [n.get("text") for n in screen_nodes() if n.get("text") in messages]
        photo(name+"-chat",review,"offline chat entry",width)
        activate("看屏协助",width)
        time.sleep(.75)
        if current():raise RuntimeError("Unexpected initial preview")
        photo(name+"-start",review,"opened via offline chat",width)
        for key,label,expect in [("view","仅授权看屏","预览 · 仅看屏"),
                                 ("operate","授权点击和输入","预览 · 看屏及操作"),
                                 ("stop","停止协助","已停止协助")]:
            tapped,rect=activate(label,width)
            frame=name+"-"+key
            photo(frame+"-first",review,"offline preview, earliest frame",width,tapped)
            time.sleep(max(0,1.15-(time.monotonic()-tapped)))
            photo(frame+"-settled",review,"offline preview, settled",width,tapped)
            read=current()
            journal[frame+"-settled"].update(control=rect,expected=expect,visible=read)
            if read!=[expect]:raise RuntimeError("Wrong settled text: "+key)
        activate("返回",width)
        time.sleep(.75)
        photo(name+"-returned",review,"return to offline chat",width)
        activate("看屏协助",width)
        time.sleep(.75)
        photo(name+"-again",review,"reopen via chat, no permission retained",width)
        if current():raise RuntimeError("Preview survived reopening")
    def gift_page(width):
        require_geometry(device,width)
        open_app(review,"coupon-balance")
        name="gift-"+str(width)
        photo(name+"-origin",review,"coupon detail before opening rules",width)
        activate("企业专属抵扣券 · 抵扣规则",width)
        time.sleep(.8)
        photo(name+"-start",review,"rules via coupon detail only, no first-login dialog",width)
        def geometry():
            nodes=screen_nodes()
            views=[n for n in nodes if n.get("class")=="android.widget.ScrollView"]
            if len(views)!=1:raise RuntimeError("Gift scroll viewport")
            scroll=views[0]
            rows=[(n.get("text","").replace(" ","").replace("\n",""),n) for n in scroll.iter("node") if n.get("text")]
            first=next((node for text,node in rows if all(k in text for k in ("两名已绑定","不含管理员","通过企业认证","实际到账满人民币1,000元"))),None)
            last=next((node for text,node in rows if "50%" in text and "30%" in text and "Token" in text),None)
            return dict(viewport=bounds(scroll,width),scrollable=scroll.get("scrollable")=="true",
                        conditions=bounds(first,width) if first is not None else None,
                        last=bounds(last,width) if last is not None else None,
                        visible=[bounds(n,width) for _,n in rows if n.get("bounds")!="[0,0][0,0]"])
        begin=previous=geometry()
        journal[name+"-start"]["geometry"]=begin
        stable=0
        for _ in range(7):
            focused(review)
            shell("input","swipe",width//2,667,width//2,245,390)
            time.sleep(.8)
            after=geometry()
            stable=stable+1 if after==previous else 0
            previous=after
            if stable>=2:break
        photo(name+"-end",review,"discount terms at end; fits and scrolled reported separately",width)
        journal[name+"-end"].update(geometry=after,stableSwipes=stable,changed=begin!=after)
        final=after["last"]
        ok=begin["conditions"] and final and final[1]>after["viewport"][1] and final[3]<after["viewport"][3]
        if not ok or stable<2 or (begin["scrollable"] and begin==after):
            raise RuntimeError("Gift conditions or final rule incomplete")
        activate("返回",width)
        time.sleep(.75)
        photo(name+"-returned",review,"back to coupon detail",width)
        if not any(n.get("text")=="企业专属抵扣券 · 抵扣规则" for n in screen_nodes()):
            raise RuntimeError("Wrong destination after leaving gift rules")
    errors=[]
    def account_path(cls,route,width,source):
        require_geometry(device,width)
        open_app(cls)
        name="account-"+route+"-"+str(width)
        entry={"register":"注册账号","forgot":"忘记密码？","reset":"忘记密码"}[route]
        back="返回" if route=="reset" else "返回登录"
        def read_nav(label,required):
            focused(cls)
            nodes=[n for n in dump().iter("node") if n.get("package")==app]
            labels={n.get(k,"") for n in nodes for k in ("text","content-desc")}
            if not set(required)<=labels:
                raise RuntimeError("Wrong account page or missing controls")
            matches=[n for n in nodes if label in (n.get("text"),n.get("content-desc"))
                     and n.get("enabled")=="true" and n.get("clickable")=="true"]
            if len(matches)!=1:raise RuntimeError("Expected exactly one account navigation link")
            b=list(map(int,re.findall(r"-?\d+",matches[0].get("bounds",""))))
            if len(b)!=4 or not(0<=b[0]<b[2]<=width and 0<=b[1]<b[3]<=844):
                raise RuntimeError("Account link not fully visible")
            return b
        def tap_link(box):
            x,y,r,b=box
            focused(cls)
            shell("input","tap",(r+x)//2,(b+y)//2)
            time.sleep(.7)
        initial=["注册账号","忘记密码？"] if general else ["企业工作台","使用企业账号登录","登录"]
        link=read_nav(entry,initial)
        photo(name+"-start",cls,source+" login",width)
        tap_link(link)
        title="注册账号" if route=="register" else "忘记密码"
        submit="注册并登录" if route=="register" else "重设密码"
        close=read_nav(back,[title,"发送验证码",submit])
        photo(name+"-form",cls,source+" empty "+route,width)
        tap_link(close)
        again=read_nav(entry,initial)
        photo(name+"-returned",cls,source+" return to login",width)
        stable=again==link
        journal[name+"-returned"].update(sameEntryBounds=stable,initialBounds=link,returnBounds=again)
        print("ACCOUNT_RETURN",route,width,"stable",stable)
        if not stable:raise RuntimeError("Account link moved on return")
        if route=="reset":
            focused(cls)
            shell("input","swipe",width//2,747,width//2,322,490)
            time.sleep(.9)
            links=[read_nav(t,initial) for t in ("用户协议","隐私政策")]
            photo(name+"-footer",cls,source+" lower login links, no activation",width)
            journal[name+"-footer"]["linkBounds"]=links
            print("ACCOUNT_FOOTER",width,links)
            if any(b[3]>820 or b[3]-b[1]<20 for b in links):
                raise RuntimeError("Legal links not clear of gesture area")
    def initial_password(width):
        cls="com.xuanjun.enterprise.AccountViewsProbe"
        require_geometry(device,width)
        open_app(cls,"first-password")
        focused(cls)
        labels={n.get("text") for n in dump().iter("node") if n.get("package")==app}
        if not {"首次登录修改密码","当前密码","新密码","确认新密码","保存并重新登录","退出登录"}<=labels:
            raise RuntimeError("Incomplete initial password form")
        photo("first-password-"+str(width)+"-form",cls,"isolated empty first-password form",width)
    def record_case(name,step,*args):
        nonlocal active_case
        active_case=name
        journal[name]={"state":"incomplete"}
        report()
        try:
            record_attempt(journal,errors,name,step,*args)
        finally:
            active_case=None
            report()
    def visit(key):
        open_app(review,key)
        photo(key,review,"isolated native UI source only")
    if not general and os.getenv("UI_SCOPE")!="amounts":
        for width in (390,320):
            record_case("account-reset-"+str(width),account_path,"com.xuanjun.enterprise.AccountViewsProbe","reset",width,"isolated enterprise form")
            record_case("first-password-"+str(width),initial_password,width)
    if os.getenv("UI_SCOPE")=="account-views" and not general:
        print("ACCOUNT_VIEWS",app,len([v for v in journal.values() if "frame" in v]),"gaps",len(errors))
        return errors
    # The offline wallet routes never enter a purchase, a payment or the order service.
    from wallet_views import check_wallet
    for logical_width,factor in [(390,1),(320,1),(390,3)]:
        record_case("money-%d-%d"%(logical_width,factor),check_wallet,
                    device,shell,lambda key:open_app(review,key),lambda:focused(review),screen_nodes,
                    require_geometry,journal,report,out,general,logical_width,factor)
    if os.getenv("UI_SCOPE")=="amounts":
        print("AMOUNT_VIEWS",app,len([v for v in journal.values() if "frame" in v]),"gaps",len(errors))
        return errors
    shell("wm","density","160")
    require_geometry(device,390)
    for key in spec["routes"]:
        try:
            visit(key)
        except (RuntimeError,subprocess.SubprocessError,ET.ParseError) as error:
            errors.append(key)
            journal[key]=dict(state="missing",reason=type(error).__name__)
            print("UNVERIFIED",key,type(error).__name__,str(error)[:80] if isinstance(error,RuntimeError) else "")
        report()
    if general:
        for width in [320,390]:
            for route,label in [("benefits","生态权益值"),("invite","邀请好友"),("share-records","明细")]:
                record_case(route+"-"+str(width),share_selection,route,width,label)
    else:
        for width in (390,320):
            record_case("gift-"+str(width),gift_page,width)
            record_case("screen-assist-"+str(width),check_assist,width)
        for route,width in [("meeting-invite",320),("meeting-invite",360),("meeting-invite",361),("meeting-invite",390),("invite",390)]:
            record_case(route+"-"+str(width),capture_selection,route,width)
    print("APP_STATES",app,len([v for v in journal.values() if "frame" in v]),"gaps",len(errors))
    for name,record in journal.items():
        if "issues" in record:print("UI_GAP",name,record["issues"])
        if name.endswith(("-end","-after-scroll","-stop-settled","-back","-returned","-checked-true")):
            print("ENTRY_VIEW",name,record.get("position"),record.get("caseState"),record.get("afterTapMs"),
                  record.get("sameAsBeforeLeaving"),record.get("sameAsEntry"),record.get("visible"),record.get("measuredOffsetsPx"))
    return errors
