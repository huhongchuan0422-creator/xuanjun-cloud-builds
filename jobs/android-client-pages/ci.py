"""Compile the enterprise home view and inspect original controls in an ephemeral Android emulator."""
import hashlib,json,os,pathlib,re,shutil,subprocess,sys,time,zipfile
from pathlib import Path
if os.getenv("XJ_CLOUD_ONLY")!="1" or os.getenv("RUNNER_ENVIRONMENT")!="github-hosted" or os.getenv("RUNNER_OS")!="Linux":
    raise SystemExit("Hosted Linux required")
source=Path(__file__).resolve().parent
work,out,extract=(Path(os.environ["XJ_"+k]) for k in ("WORK","OUT","EXTRACT"))
sdk=Path(os.environ["ANDROID_HOME"])
cmd=sdk/"cmdline-tools/latest/bin"
adb=sdk/"platform-tools/adb"
jar=sdk/"platforms/android-35/android.jar"
build=sdk/"build-tools/35.0.0"
def run(*args,**kw):
    return subprocess.run([str(v) for v in args],check=True,timeout=kw.pop("timeout",900),**kw)
def sha(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()
from android_pages import require_clean_emulator,capture
clients=source.parents[1]/"clients"
common=clients/"android-shared"
icon=common/"res/drawable-nodpi/xuanjun.png"
shared=source.parent/"android-enterprise-ui"
cases={
  "enterprise":{"pkg":"org.example.xjenterpriseviews","review":"com.xuanjun.enterprise.IsolatedViews",
      "routes":["meeting","meeting-invite","invite","gift","coupon-balance","screen-assist","profile","settings","staff","help"]},
  "general":{"pkg":"com.xuanjun.customer.nativeqa","review":"com.xuanjun.customer.review.ReviewActivity",
      "routes":["benefits","share-records","invite","share","chat-invite","meeting-invite","settings","feedback","balance","orders","income-detail","package-balance","packages","coupon-list","trade","withdraw","withdraw-income","deposit"]}}
target=os.environ["CLIENT"]
cases={target:cases[target]}
def compile_ui(name,spec):
    folder=work/name
    folder.mkdir()
    src=clients/(name+"-android")
    main=spec["review"]
    pkg=spec["pkg"]
    enterprise=name=="enterprise"
    output=folder/"classes";output.mkdir()
    account='<activity android:name="com.xuanjun.enterprise.AccountViewsProbe" android:exported="true" />' if enterprise else ""
    manifest=folder/"AndroidManifest.xml"
    label="玄钧AI新企业版" if enterprise else "玄钧AI新"
    manifest.write_text(f"""<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="{pkg}" android:versionName="ui-source" android:versionCode="1">
      <uses-sdk android:minSdkVersion="28" android:targetSdkVersion="35"/>
      <application android:label="{label}" android:allowBackup="false" android:theme="@android:style/Theme.Material.Light.NoActionBar">
        <activity android:name="{main}" android:exported="true" />
        {account}
      </application></manifest>""",encoding="utf8")
    raw=folder/"raw.apk"
    res=folder/"assets.zip"
    run(build/"aapt2","compile","--dir",common/"res","-o",res)
    run(build/"aapt2","link","-o",raw,"-I",jar,"--manifest",manifest,"--java",folder,
        "--custom-package",main.rsplit(".",1)[0],res)
    listing=json.loads((clients/"sources.json").read_text("utf8"))
    for filename in ("general-android/WorkspacePages.java","enterprise-android/EnterprisePages.java","enterprise-android/EnterpriseAccountViews.java"):
        if sha(clients/filename)!=listing[filename]["sha256"]:raise RuntimeError("Source manifest mismatch "+filename)
    sources=sorted(src.glob("*.java"))+sorted(common.glob("*.java"))+list(folder.rglob("R.java"))
    if enterprise:sources.extend([source/"IsolatedViews.java",source/"AccountViewsProbe.java"])
    run("javac","-encoding","UTF-8","--release","8","-classpath",jar,"-d",output,*sources)
    run(build/"d8","--lib",jar,"--min-api","28","--output",folder,*sorted(output.rglob("*.class")))
    font=shared/"enterprise-icons.ttf" if enterprise else src/"review-icons.ttf"
    assert sha(font)==("f00209ed193c1b20fc8d611d49712360db9126912cb05e00b0040e2ba6451cad" if enterprise
                       else "9942775b4b9bd1273407ec897700b76e518ec9bd9f623ac7de927d155c9c58ff")
    with zipfile.ZipFile(raw,"a") as z:
        z.write(folder/"classes.dex","classes.dex")
        z.write(font,"assets/"+font.name)
        z.write(shared/"LICENSE","assets/licenses/Bootstrap-Icons.txt")
        z.write(icon,"assets/xuanjun-ai-xin.png")
        z.writestr("assets/ui-language.json",b'{"zh-cn":{}}')
    run(build/"zipalign","-f","4",raw,folder/"aligned.apk")
    apk=work/(name+".apk")
    run(build/"apksigner","sign","--ks",work/"emulator.jks","--ks-pass","env:XJ_EMULATOR_PASS","--out",apk,folder/"aligned.apk")
    return dict(sha256=sha(apk),bytes=apk.stat().st_size,dex=sha(folder/"classes.dex"),
                inputs={p.name:sha(p) for p in sources})
if sys.argv[1]=="build":
    run("javac","-encoding","UTF-8","-d",work,source/"WalletMetrics.java",source/"AccountMetrics.java",source/"LedgerEdge.java")
    from android_pages import validate_failure_reporting
    validate_failure_reporting()
    assert sha(icon)=="4cb462c749365167733b97fbb19608d3982b92940150089014e4c3cf34a30dfe"
    if not jar.exists() or not build.exists():run(cmd/"sdkmanager","platforms;android-35","build-tools;35.0.0")
    key=work/"emulator.jks"
    os.environ["XJ_EMULATOR_PASS"]=os.urandom(24).hex()
    run("keytool","-genkeypair","-keystore",key,"-alias","fixture","-storepass:env","XJ_EMULATOR_PASS",
        "-keyalg","RSA","-keysize","2048","-validity","1","-dname","CN=Offline UI")
    try:
        failed=[]
        for name,spec in cases.items():
            try:spec.update(compile_ui(name,spec))
            except subprocess.CalledProcessError:failed.append(name)
        if failed:raise SystemExit("Source compile failed: "+",".join(failed))
        (work/"ui.json").write_text(json.dumps(cases,indent=2))
    finally:key.unlink(missing_ok=True)
elif sys.argv[1]=="unpack":
    cases=json.loads((work/"ui.json").read_text())
    for name,spec in cases.items():
        apk=work/(name+".apk")
        assert sha(apk)==spec["sha256"]
        run(build/"apksigner","verify",apk)
        permissions=run(build/"aapt","dump","permissions",apk,stdout=subprocess.PIPE).stdout
        assert b"uses-permission:" not in permissions
        with zipfile.ZipFile(apk) as archive:
            for file in ("classes.dex","AndroidManifest.xml"):
                archive.extract(file,extract/name)
            assert sha(extract/name/"classes.dex")==spec["dex"]
            assert archive.read("assets/xuanjun-ai-xin.png")==icon.read_bytes()
elif sys.argv[1]=="test":
    cases=json.loads((work/"ui.json").read_text())
    image="system-images;android-35;google_apis;x86_64"
    run(cmd/"sdkmanager","emulator","platform-tools",image,stdout=subprocess.DEVNULL)
    if not os.access("/dev/kvm",os.R_OK|os.W_OK):
        run("sudo","setfacl","-m","u:"+os.environ["USER"]+":rw","/dev/kvm")
    userdir=work/"android-user"
    avddir=userdir/"avd"
    avddir.mkdir(parents=True,exist_ok=True)
    os.environ.update(ANDROID_AVD_HOME=str(avddir),ANDROID_USER_HOME=str(userdir),ANDROID_EMULATOR_HOME=str(userdir))
    run(cmd/"avdmanager","create","avd","--force","--name","xjclean","--path",avddir/"xjclean.avd","--package",image,input=b"no\n")
    run(cmd/"avdmanager","list","avd")
    if not (avddir/"xjclean.ini").exists():
        candidates=[item for base in (userdir,Path.home()/".android",Path.home()/".config"/".android",Path.home()/".config"/"android") if base.is_dir() for item in base.rglob("xjclean.ini")]
        if len(candidates)!=1:raise RuntimeError("Missing unique AVD index")
        os.environ["ANDROID_AVD_HOME"]=str(candidates[0].parent)
    ini=avddir/"xjclean.avd"/"config.ini"
    original=ini.read_text(encoding="utf8").splitlines()
    attributes={"hw.lcd.width":"390","hw.lcd.height":"844","hw.lcd.density":"160","showDeviceFrame":"no","hw.keyboard":"yes"}
    kept=[l for l in original if l.split("=",1)[0].strip() not in attributes]
    ini.write_text("\n".join(kept+[k+"="+v for k,v in attributes.items()])+"\n",encoding="utf8")
    available=run(sdk/"emulator/emulator","-list-avds",stdout=subprocess.PIPE)
    assert b"xjclean" in available.stdout, "AVD index not discovered"
    run(adb,"start-server")
    def device(*args,**kw):
        return run(adb,"-s","emulator-5554",*args,**kw)
    with (work/"boot.log").open("wb") as log:
        emu=subprocess.Popen([sdk/"emulator/emulator","-avd","xjclean","-no-window","-no-snapshot","-no-audio","-no-boot-anim","-gpu","swiftshader_indirect","-port","5554","-accel","on","-memory","2048","-cores","2"],stdout=log,stderr=log)
        try:
            for _ in range(150):
                if emu.poll() is not None:raise RuntimeError("Emulator quit before ADB could connect")
                devices=run(adb,"devices",stdout=subprocess.PIPE).stdout
                if b"emulator-5554\tdevice" in devices:break
                time.sleep(1)
            else:raise TimeoutError("Emulator was not ready for ADB")
            for _ in range(120):
                if device("shell","getprop","sys.boot_completed",stdout=subprocess.PIPE,timeout=10).stdout.strip()==b"1":break
                time.sleep(2)
            else:raise RuntimeError("Emulator startup incomplete")
            device("shell","wm","density","160")
            time.sleep(2)
            def shell(*args):
                return device("shell",*args,stdout=subprocess.PIPE,timeout=20).stdout.decode("utf-8","replace").strip()
            shell("cmd","connectivity","airplane-mode","enable")
            shell("svc","wifi","disable")
            shell("svc","data","disable")
            shell("input","keyevent","KEYCODE_WAKEUP")
            shell("wm","dismiss-keyguard")
            for name,spec in cases.items():
                app=spec["pkg"]
                if os.environ.get("UI_SCOPE")=="amounts":
                    spec["routes"]=(["wallet","bill-detail","coupon-balance","stored-balance","service-balance"] if name=="enterprise"
                                    else ["coupon-list","coupon-hundred","coupon"])
                    spec["scope"]="Disconnected wallet views only, no customer install or service"
                require_clean_emulator(shell,app)
                apk=work/(name+".apk")
                assert sha(apk)==spec["sha256"]
                device("install","-t",apk,timeout=140)
                folder=work/("views-"+name);folder.mkdir()
                try:
                    spec["gaps"]=capture(device,spec,folder,apk)
                    if name=="enterprise" and os.environ.get("UI_SCOPE")!="amounts":
                        for route in ("account-reset","first-password"):
                            for width in (320,390):
                                frame=folder/(route+"-"+str(width)+"-form.png")
                                if frame.exists():
                                    run("java","-cp",work,"AccountMetrics",frame,width)
                except Exception as err:
                    import traceback
                    print("GAP_ORIGIN",[(Path(f.filename).name,f.lineno,f.name) for f in traceback.extract_tb(err.__traceback__)][-6:])
                    spec["gaps"]=[type(err).__name__]
                    print("UI_GAP",name,type(err).__name__,str(err)[:110] if isinstance(err,RuntimeError) else "")
                shell("am","force-stop",app)
                if (folder/"routes.json").exists():shutil.copyfile(folder/"routes.json",out/(name+"-routes.json"))
                for image in folder.glob("*.png"):
                    shutil.copyfile(image,out/(name+"-"+image.name))
        finally:
            emu.terminate()
            try:emu.wait(25)
            except subprocess.TimeoutExpired:emu.kill()
    (out/"native-views.json").write_text(json.dumps(dict(scope="UI source with offline host, no external permissions or production rollout",commit=os.environ["GITHUB_SHA"],cases=cases),indent=2),encoding="utf8")
    if any(s["gaps"] for s in cases.values()):raise RuntimeError("Incomplete UI states, review UI_GAP")
else:raise SystemExit(2)
