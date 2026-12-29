"""Isolated presentation code compiled on the GitHub Windows image only."""
import os,sys,json,zipfile,subprocess,hashlib
from pathlib import Path
if os.getenv("RUNNER_ENVIRONMENT")!="github-hosted" or os.getenv("RUNNER_OS")!="Windows" or os.getenv("XJ_CLOUD_ONLY")!="1":
    raise SystemExit("Hosted Windows required")
source=Path(__file__).resolve().parent
work,extract,out=(Path(os.environ["XJ_"+k]) for k in ("WORK","EXTRACT","OUT"))
def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()
stage=work/"visual.zip"
if sys.argv[1]=="build":
    fx=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319"
    refs=["WindowsBase","PresentationFramework","PresentationCore","UIAutomationClient","UIAutomationTypes","UIAutomationProvider"]
    exe=work/"Presentation.exe"
    subprocess.run([fx/"csc.exe","/nologo","/codepage:65001","/out:"+str(exe),"/r:System.Xaml.dll","/r:System.Web.Extensions.dll","/r:System.Drawing.dll",*["/r:"+str(fx/"WPF"/(ref+".dll")) for ref in refs],"Controls.cs","Probe.cs","ExtraViews.cs"],cwd=source,check=True)
    with zipfile.ZipFile(stage,"w") as package:
        package.write(exe,exe.name)
    (work/"sha256").write_text(digest(exe),"ascii")
elif sys.argv[1]=="unpack":
    with zipfile.ZipFile(stage) as z:
        assert z.namelist()==["Presentation.exe"]
        exe=extract/"Presentation.exe"
        exe.write_bytes(z.read("Presentation.exe"))
    assert digest(exe)==(work/"sha256").read_text("ascii")
elif sys.argv[1]=="test":
    exe=extract/"Presentation.exe"
    assert digest(exe)==(work/"sha256").read_text("ascii")
    for host in ["powershell.exe","pwsh.exe"]:
        running=subprocess.run([host,"-NoProfile","-NonInteractive","-File",str(source/"scalar.ps1")],check=True,timeout=60)
    result=subprocess.run([exe],cwd=extract,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=90)
    text=result.stdout.decode("utf8",errors="replace")
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    print(text)
    result.check_returncode()
    assert "WPF_CHECKS " in text
    for w in [1058,650]:
        assert digest(out/f"catalogue-top-{w}.png")==digest(out/f"catalogue-return-{w}.png")
    from check_geometry import check
    count=check()
    print("SCROLL_GEOMETRY_RULES",count)
    groups=[json.loads(line) for line in (extract/"gift-geometry.jsonl").read_text(encoding="utf-8-sig").splitlines()]
    assert [g["group"] for g in groups]==["defer","first","unmet","first-met","met"]
    for g in groups:
        copy=g["copy"]
        assert copy["complete"] and copy["contentMatches"] and copy["clearance"]>0
        if g["group"] in ("unmet","met"):
            assert copy["state"]==g["group"] and copy["staff"] and copy["verification"] and copy["topup"]
        else:assert not copy["terms"]
        assert g["wholeWindow"] and (out/(g["group"]+"-gift-window.png")).is_file()
        assert len(g["buttons"])==2 and abs(g["insetLeft"]-g["insetRight"])<=1
        assert abs(g["center"]-g["midpoint"])<=.5
        assert all((out/(g["group"]+"-gift-whole"+extra+".png")).is_file() for extra in ("","-raster-120","-raster-144"))
    assert digest(out/"unmet-gift-window.png")!=digest(out/"met-gift-window.png")
    assert digest(out/"first-gift-window.png")==digest(out/"first-met-gift-window.png")
    print("GIFT_GROUPS",json.dumps(groups))
    report={"geometryChecks":count,"geometrySource":digest(source/"scroll_metrics.py"),"gift":groups,"scope":"Isolated production WPF status/button methods, gift modal, disclosure, header, language selection and catalogue viewport. Synthetic participants and permissions. No network, audio, customer data, billing or install.", "commit":os.environ["GITHUB_SHA"], "sha256":digest(exe),"bytes":exe.stat().st_size,"code":{p.name:digest(p) for p in source.glob("*.cs")},"assertions":text.splitlines()}
    (out/"checks.json").write_text(json.dumps(report,ensure_ascii=False,indent=1),"utf8")
else:
    raise SystemExit("Unknown stage")