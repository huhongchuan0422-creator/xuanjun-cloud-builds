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
def selected_chinese(shell,app):
    answer=shell("cmd","locale","get-app-locales",app,"--user","0")
    return re.search(r"\[zh[-_]CN\]",answer,re.I) is not None

def set_chinese(shell,app):
    shell("cmd","locale","set-app-locales",app,"--user","0","--locales","zh-CN")
    if not selected_chinese(shell,app):raise RuntimeError("Simplified Chinese was not applied")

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

def run(*args,**kw):
    return subprocess.run(args,check=True,timeout=kw.pop("timeout",900),**kw)
def sha(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()
app="org.example.xjhomecheck"
apk=work/"home-check.apk"
if sys.argv[1]=="build":
    if not jar.exists() or not build.exists():
        run(cmd/"sdkmanager","platforms;android-35","build-tools;35.0.0")
    font=source/"enterprise-icons.ttf"
    assert sha(font)=="f00209ed193c1b20fc8d611d49712360db9126912cb05e00b0040e2ba6451cad"
    (work/"classes").mkdir()
    run("javac","-encoding","UTF-8","--release","8","-classpath",jar,"-d",work/"classes",source/"HomeActivity.java")
    run(build/"d8","--lib",jar,"--min-api","28","--output",work,*sorted((work/"classes").rglob("*.class")))
    raw=work/"raw.apk"
    run(build/"aapt2","link","-o",raw,"-I",jar,"--manifest",source/"AndroidManifest.xml")
    with zipfile.ZipFile(raw,"a") as z:
        z.write(work/"classes.dex","classes.dex")
        z.write(font,"assets/enterprise-icons.ttf")
        z.write(source/"LICENSE","assets/licenses/Bootstrap-Icons.txt")
    run(build/"zipalign","-f","4",raw,work/"aligned.apk")
    # The throwaway emulator signature never leaves the runner.
    key=work/"emulator.jks"
    os.environ["XJ_EMULATOR_PASS"]=os.urandom(24).hex()
    run("keytool","-genkeypair","-keystore",key,"-alias","fixture","-storepass:env","XJ_EMULATOR_PASS","-keyalg","RSA","-keysize","2048","-validity","1","-dname","CN=UI verification")
    run(build/"apksigner","sign","--ks",key,"--ks-pass","env:XJ_EMULATOR_PASS","--out",apk,work/"aligned.apk")
    key.unlink()
    (work/"expected").write_text(sha(apk))
elif sys.argv[1]=="unpack":
    assert sha(apk)==(work/"expected").read_text()
    run(build/"apksigner","verify",apk)
    run(build/"zipalign","-c","4",apk)
    with zipfile.ZipFile(apk) as z:
        for name in ["classes.dex","AndroidManifest.xml","assets/enterprise-icons.ttf","assets/licenses/Bootstrap-Icons.txt"]:
            z.extract(name,extract)
    assert sha(extract/"classes.dex")==sha(work/"classes.dex")
    assert sha(extract/"assets/enterprise-icons.ttf")==sha(source/"enterprise-icons.ttf")
elif sys.argv[1]=="test":
    assert sha(apk)==(work/"expected").read_text()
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
    def collect(name):
        return device("exec-out","run-as",app,"cat","files/"+name,stdout=subprocess.PIPE,timeout=15).stdout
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
            require_clean_emulator(shell,app)
            def must_refuse(inventory,key,reason):
                try:require_clean_emulator(inventory,key)
                except (RuntimeError,subprocess.CalledProcessError) as error:
                    if reason not in str(error):raise
                else:raise RuntimeError("unexpected clean result")
            def offline(*args):
                if args[0]=="am":return "0"
                raise subprocess.CalledProcessError(1,["adb","offline"])
            must_refuse(offline,app,"non-zero")
            must_refuse(lambda *args:"0" if args[0]=="am" else "",app,"unavailable")
            must_refuse(lambda *args:"0" if args[0]=="am" else "package:android\nError: invalid",app,"unavailable")
            must_refuse(lambda *args:"10",app,"primary user")
            device("install","-t",apk,timeout=120)
            must_refuse(shell,app,"Preexisting")
            set_chinese(shell,app)
            raw=shell("dumpsys","package",app)
            packageVersion=re.search(r"^\s*versionName=(\S+)",raw,re.M)
            print("LOCALE_SELECTED",selected_chinese(shell,app))
            print("IDENTITY_FIELDS",bool(re.search(r"^\s*(?:userId|appId)=(\d+)",raw,re.M)),bool(re.search(r"^\s*firstInstallTime=(.+)$",raw,re.M)))
            if not re.search(r"^\s*(?:userId|appId)=(\d+)",raw,re.M) or not re.search(r"^\s*firstInstallTime=(.+)$",raw,re.M):
                raise RuntimeError("Missing package identity")
            base=shell("pm","path",app)
            if not re.fullmatch(r"package:/data/app/[a-zA-Z0-9+/=_~.-]+/base\.apk",base):raise RuntimeError("Missing unique installed APK")
            if shell("sha256sum",base[8:]).split()[0]!=sha(apk):raise RuntimeError("Installed payload differs")
            print("INSTALLED_PAYLOAD_MATCH")
            require_clean_emulator(shell,app+".suffix")
            sizes=[]
            for width in (320,360,361,390):
                samples=require_geometry(device,width)
                sizes.append([width,*samples[-1]])
                print("VIEWPORT",width,"frames",len(samples),"first",samples[0],"last",samples[-1])
            print("EMU_GEOMETRY",sizes)
            print("INVENTORY clean, installed, suffix, empty, malformed, wrong user, offline PASS")
            (out/"emulator-geometry.json").write_text(json.dumps(dict(dimensions=sizes,inventory="checked; no package names collected")))
            if sizes[-1]!=[390,390,844]:raise RuntimeError("Emulator primary capture geometry mismatch")
            device("shell","am","start","-W","-n",app+"/.HomeActivity")
            for _ in range(20):
                summary=collect("result.txt").decode("utf8","replace")
                if summary.startswith(("PASS ","FAIL ")):break
                time.sleep(1)
            print("HOME_RESULT",summary[:220])
            trace=device("logcat","-d","-s","System.out:I","*:S",stdout=subprocess.PIPE).stdout.decode("utf8","replace")
            if "DISPLAY_LABELS_PASS" in trace:print("DISPLAY_LABELS_PASS")
            for line in trace.splitlines():
                if "BOX_FRAME " in line:print("BOX_FRAME",line.split("BOX_FRAME ")[-1][:40])
            if not summary.startswith("PASS "):
                diagnostic=device("logcat","-d","-t","150","AndroidRuntime:E","*:S",stdout=subprocess.PIPE).stdout.decode("utf8","replace")
                print("\n".join(l[:200] for l in diagnostic.splitlines() if "Exception" in l or app in l)[:550])
                raise RuntimeError("Home page did not pass")
            (out/"label-distinction.png").write_bytes(collect("label-distinction.png"))
            for line in trace.splitlines():
                if "NUMBER_INK " in line:print("NUMBER_INK",line.split("NUMBER_INK ")[-1][:40])
            for phase in (0,1,2):
                name=f"checks-{phase}.png"
                frame=collect(name)
                assert frame[:4]==b"\x89PNG"
                (out/name).write_bytes(frame)
            assert sha(out/"checks-1.png")!=sha(out/"checks-2.png")
            for size in [12,18,24,32,36]:
                name=f"fields-{size}.png"
                data=collect(name)
                assert data[:4]==b"\x89PNG" and int.from_bytes(data[16:20],"big")==size
                (out/name).write_bytes(data)
            for width in [320,390]:
                for state in ["selected","left","right","initial","again"]:
                    name=f"tabs-{width}-{state}.png"
                    data=collect(name)
                    assert data[:4]==b"\x89PNG" and int.from_bytes(data[16:20],"big")==width
                    (out/name).write_bytes(data)
                assert sha(out/f"tabs-{width}-selected.png")==sha(out/f"tabs-{width}-again.png")
                assert sha(out/f"tabs-{width}-left.png")!=sha(out/f"tabs-{width}-right.png")
                for mode in ["collapsed","expanded","returned","links","meeting","picker","back"]:
                    name=f"home-{width}-{mode}.png"
                    data=collect(name)
                    assert data[:4]==b"\x89PNG" and int.from_bytes(data[16:20],"big")==width
                    (out/name).write_bytes(data)
                assert sha(out/f"home-{width}-meeting.png")==sha(out/f"home-{width}-back.png")
                assert sha(out/f"home-{width}-collapsed.png")==sha(out/f"home-{width}-returned.png")!=sha(out/f"home-{width}-expanded.png")
        except BaseException:
            print((work/"boot.log").read_text(errors="replace")[-1100:])
            raise
        finally:
            emu.terminate()
            try:emu.wait(25)
            except subprocess.TimeoutExpired:emu.kill()
    result={"scope":"Native home, invite dock and general login link, invitation, date icon, picker, resize and enterprise quote tab view edges, native invitation indicators with PixelCopy. Isolated Android fixture. No customer session, production server or release APK.","summary":summary,"source":sha(source/"HomeActivity.java"),"commit":os.environ["GITHUB_SHA"],"apk":sha(apk),"apkBytes":apk.stat().st_size,"dex":sha(extract/"classes.dex")}
    (out/"result.json").write_text(json.dumps(result,indent=1))
else:raise SystemExit("Unexpected phase")