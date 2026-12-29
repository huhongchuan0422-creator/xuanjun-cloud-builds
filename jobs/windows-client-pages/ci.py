"""Compile the two approved WPF source sets, without production session or release files."""
import os,sys,hashlib,subprocess,json,zipfile
from pathlib import Path
if (os.getenv("RUNNER_ENVIRONMENT")!="github-hosted" or os.getenv("RUNNER_OS")!="Windows"
    or os.getenv("XJ_CLOUD_ONLY")!="1"):raise SystemExit("Hosted Windows only")
here=Path(__file__).resolve().parent
root=here.parents[1]/"clients"
work,out,ex=(Path(os.environ["XJ_"+k]) for k in ("WORK","OUT","EXTRACT"))
fx=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319"
refs=["PresentationFramework","PresentationCore","WindowsBase","UIAutomationClient","UIAutomationTypes","UIAutomationProvider"]
names=("general","enterprise")
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def compile_cs(binary,files,define):
    cmd=[fx/"csc.exe","/nologo","/target:exe","/codepage:65001","/define:"+define,"/out:"+str(binary),
         *["/r:"+str(fx/"WPF"/(k+".dll")) for k in refs],
         "/r:System.Xaml.dll","/r:System.Web.Extensions.dll","/r:System.Drawing.dll",*files]
    if define=="ENTERPRISE":
        logo=root/"android-shared/res/drawable-nodpi/xuanjun.png"
        assert digest(logo)=="4cb462c749365167733b97fbb19608d3982b92940150089014e4c3cf34a30dfe"
        cmd.insert(4,"/resource:"+str(logo)+",enterprise.login.brand")
    return subprocess.run(cmd,timeout=120).returncode
if sys.argv[1]=="build":
    failed=[]
    for name in names:
        files=[*sorted((root/"windows-shared").glob("*.cs")),*sorted((root/(name+"-windows")).glob("*.cs")),here/"PageChecks.cs"]
        if name=="enterprise":
            files.extend([here/"CheckoutViews.cs",here/"NavigationChecks.cs",here/"PeopleViews.cs",here/"LoginView.cs",here/"RecoveryView.cs"])
            info=json.loads((root/"sources.json").read_text("utf-8"))
            for rel in ("enterprise-windows/EnterpriseClient.cs","enterprise-windows/EnterpriseSettings.cs"):
                assert digest(root/rel)==info[rel]["sha256"],"View source differs from manifest"
        if compile_cs(work/(name+".exe"),files,name.upper()):failed.append(name)
    for check in ("FamilyReview","InspectInstalled"):
        if compile_cs(work/(check+".exe"),[here/(check+".cs"),here/"ReviewViewport.cs"],"UI_ONLY"):failed.append(check)
    if compile_cs(work/"Viewport.exe",[root/"windows-shared/Workspace.cs",here/"ReviewViewport.cs",here/"ViewportChecks.cs"],"UI_ONLY"):failed.append("Viewport")
    if failed:raise SystemExit("Compile failed: "+",".join(failed))
    with zipfile.ZipFile(work/"views.zip","w") as package:
        for name in (*names,"Viewport"):package.write(work/(name+".exe"),name+".exe")
elif sys.argv[1]=="unpack":
    with zipfile.ZipFile(work/"views.zip") as package:
        for name in (*names,"Viewport"):
            path=ex/(name+".exe")
            path.write_bytes(package.read(path.name))
            assert digest(path)==digest(work/path.name)
elif sys.argv[1]=="test":
    report={"commit":os.environ["GITHUB_SHA"],"scope":"UI source methods only. Installer readers compiled but not invoked."}
    for name in names:
        file=ex/(name+".exe")
        assert digest(file)==digest(work/file.name)
        process=subprocess.run([file],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=80)
        result=process.stdout.decode("utf-8","replace").strip()
        sys.stdout.reconfigure(encoding="utf-8")
        print(result)
        process.check_returncode()
        result=result.splitlines()[-1]
        assert result.startswith(name.upper()+"_METHODS ")
        report[name]=dict(sha256=digest(file),size=file.stat().st_size,checks=int(result.split()[-1]))
    viewport=ex/"Viewport.exe"
    assert digest(viewport)==digest(work/viewport.name)
    subprocess.run([viewport],cwd=work,timeout=65,check=True)
    records=[json.loads(row) for row in (work/"review-viewports.jsonl").read_text(encoding="utf8").splitlines()]
    assert all(row["matches"] for row in records)
    reads=[row for row in records if row["key"]!="resize"]
    assert len(reads)==11 and {tuple(row["requested"]) for row in reads}=={(1140,761),(1140,767),(1140,806),(806,525),(1260,760),(852,602),(1260,835),(1260,910),(1260,836)}
    for row in reads:print("READER_VIEWPORT",json.dumps(row))
    (out/"reader-sizes.json").write_text(json.dumps(reads,indent=2))
    report["readerSizes"]=dict(count=len(reads),scope="empty native test window only",source=digest(here/"ReviewViewport.cs"))
    captures=json.loads((out/"purchase-frames.json").read_text(encoding="utf-8-sig"))
    assert len(captures)==12 and len({row["name"] for row in captures})==12
    for row in captures:
        assert row["mode"]=="owned"
        for variant in ("open","bottom","coupon"):
            png=out/(row["name"]+"-"+variant+".png")
            row[variant+"Sha256"]=digest(png)
    report["offlineCheckout"]=captures
    rail=json.loads((out/"rail-states.json").read_text(encoding="utf-8-sig"))
    expected={"wide","compact","returned","short","short-end","long-end","long-reopen","service","settings"}
    expected.update({"section-"+str(i) for i in range(4)})
    assert len(rail)==len(expected) and {r["name"] for r in rail}==expected
    for r in rail:
        png=out/("rail-"+r["name"]+".png")
        extent=(806,525) if r["name"].startswith(("long","short")) else (1140,767 if r["name"]=="compact" else 806)
        assert (r["outerWidth"],r["outerHeight"])==extent
        assert len(r["selected"])==1 and r["viewportBottom"]<=r["footerY"]+.5
        r["sha256"]=digest(png)
        r["bytes"]=png.stat().st_size
    report["isolatedNavigation"]=rail
    people=json.loads((out/"people.json").read_text("utf-8-sig"))
    states={"invite":("empty","one","two","clear","external","joined"),
            "nickname":("default","long","return")}
    expected={f"{view}-{width}-{state}" for width in (806,1140) for view in states for state in states[view]}
    assert len(people)==len(expected) and {v["id"] for v in people}==expected
    for v in people:
        nm=v["id"]
        assert v["client"]==([1140,806] if "-1140-" in nm else [806,525])
        image=out/(nm+".png")
        v["sha256"]=digest(image)
        v["bytes"]=image.stat().st_size
    byId={row["id"]:row for row in people}
    for size in ("806","1140"):
        def view(screen,state):return byId[f"{screen}-{size}-{state}"]
        assert len({view("invite",state)["sha256"] for state in ("empty","one","two","external","joined")})==5
        assert view("invite","empty")["sha256"]==view("invite","clear")["sha256"]
        assert view("nickname","default")["sha256"]==view("nickname","return")["sha256"]
        assert view("nickname","default")["sha256"]!=view("nickname","long")["sha256"]
        for state in ("empty","one","two","clear"):
            assert len(view("invite",state)["circles"])==3
    report["people"]=people
    fields={state:digest(out/("login-fields-"+state+".png")) for state in
            ("empty","mail","filled","busy","mail-cleared","cleared")}
    assert fields["empty"]==fields["cleared"]
    assert len({fields[k] for k in ("empty","mail","filled","mail-cleared")})==4
    report["loginFields"]=fields
    recovery=["recovery-address","recovery-code"]+["help-%d-%s"%(w,state) for w in (1140,806) for state in ("top","bottom")]
    report["recovery"]={name:digest(out/(name+".png")) for name in recovery}
    assert len(set(report["recovery"].values()))==6
    (out/"source-checks.json").write_text(json.dumps(report,indent=2))
else:raise SystemExit(2)
