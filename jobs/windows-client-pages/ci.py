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
    return subprocess.run(cmd,timeout=120).returncode
if sys.argv[1]=="build":
    failed=[]
    for name in names:
        files=[*sorted((root/"windows-shared").glob("*.cs")),*sorted((root/(name+"-windows")).glob("*.cs")),here/"PageChecks.cs"]
        if name=="enterprise":
            files.extend([here/"CheckoutViews.cs",here/"NavigationChecks.cs"])
            info=json.loads((root/"sources.json").read_text("utf-8"))
            rel="enterprise-windows/EnterpriseClient.cs"
            assert digest(root/rel)==info[rel]["sha256"],"Navigation source differs from manifest"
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
    (out/"source-checks.json").write_text(json.dumps(report,indent=2))
else:raise SystemExit(2)
