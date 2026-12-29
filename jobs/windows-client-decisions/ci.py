"""Unit tests only. Isolated WPF controls only. No user input, microphone, meeting, account or external assistant."""
import hashlib,json,os,subprocess,sys,zipfile
from pathlib import Path
if os.getenv("RUNNER_OS")!="Windows" or os.getenv("RUNNER_ENVIRONMENT")!="github-hosted" or os.getenv("XJ_CLOUD_ONLY")!="1":raise SystemExit(2)
source=Path(__file__).resolve().parent
work,out,ex=(Path(os.environ["XJ_"+k]) for k in ("WORK","OUT","EXTRACT"))
fx=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319"
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(*args):return subprocess.run([str(v) for v in args],check=True,timeout=40,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
if sys.argv[1]=="build":
    # Type-check the same UI event bindings. Do not run the capture or interaction harness.
    support=source/"compile-only"
    speech=next((Path(os.environ["WINDIR"])/"Microsoft.NET/assembly/GAC_MSIL/System.Speech").glob("*/System.Speech.dll"))
    refs=["WindowsBase","PresentationCore","PresentationFramework","UIAutomationClient","UIAutomationTypes"]
    subprocess.run([fx/"csc.exe","/nologo","/codepage:65001","/target:library","/out:"+str(work/"BindingCheck.dll"),
        "/r:System.Xaml.dll","/r:System.Web.Extensions.dll","/r:"+str(speech),
        *["/r:"+str(fx/"WPF"/(n+".dll")) for n in refs],source/"DesktopAssistIntent.cs",*sorted(support.glob("*.cs"))],
        cwd=support,timeout=100,check=True)
    print("TYPE_CHECK_ONLY",sha(work/"BindingCheck.dll"))
    with zipfile.ZipFile(work/"unit.zip","w") as z:
        subprocess.run([fx/"csc.exe","/nologo","/codepage:65001","/out:"+str(work/"composer.exe"),
            "/r:System.Xaml.dll",*["/r:"+str(fx/"WPF"/(n+".dll")) for n in refs],source/"ComposerChecks.cs"],
            cwd=source,timeout=60,check=True)
        z.write(work/"composer.exe","composer.exe")
        for name,parts in [("guards",["DesktopAssistIntent.cs","DecisionCases.cs"]),("original",["CheckControlIntent.cs"])]:
            f=work/(name+".exe")
            subprocess.run([fx/"csc.exe","/nologo","/codepage:65001","/out:"+str(f),*parts],cwd=source,check=True,timeout=60)
            z.write(f,f.name)
elif sys.argv[1]=="unpack":
    with zipfile.ZipFile(work/"unit.zip") as z:
        for name in ("guards.exe","original.exe","composer.exe"):
            z.extract(name,ex)
            assert sha(ex/name)==sha(work/name)
elif sys.argv[1]=="test":
    cases=[]
    for cmd in [[ex/"original.exe",ex/"guards.exe"],[ex/"guards.exe"],[ex/"composer.exe"]]:
        result=subprocess.run(cmd,cwd=ex,check=False,timeout=60,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
        lines=result.stdout.decode("utf8","replace").strip()
        print(lines);result.check_returncode()
        cases.extend(lines.splitlines())
    assert any("13 decision cases, 0 mismatches" in line for line in cases)
    assert "CALLBACK_CHECKS 7" in cases
    assert any(x.startswith("COMPOSER_CHECKS ") and int(x.split()[1])>=30 for x in cases)
    report=dict(scope="isolated decision methods and native WPF button events only, no network, speech or desktop control",commit=os.environ["GITHUB_SHA"],
                compiledBindings=sha(work/"BindingCheck.dll"),scripts={p.relative_to(source).as_posix():sha(p) for p in source.rglob("*.cs")},results=cases)
    (out/"decision-receipt.json").write_text(json.dumps(report,indent=2))
else:raise SystemExit(2)
