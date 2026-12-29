import os
from pathlib import Path
import shutil
import subprocess
import sys

source = Path(__file__).resolve().parent
name = "EnterpriseWindowsSourceCheck.exe"
out = Path(os.environ["XJ_OUT"])
extracted = Path(os.environ["XJ_EXTRACT"])

def build():
    framework = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
    wpf = framework / "WPF"
    sources = ("DesktopLocaleBinding.cs", "Check.cs")
    references = ("WindowsBase.dll", "PresentationCore.dll", "PresentationFramework.dll")
    subprocess.run(
        [str(framework / "csc.exe"), "/nologo", "/codepage:65001",
         "/reference:System.Xaml.dll", "/target:exe", f"/out:{out / name}"]
        + [f"/reference:{wpf / reference}" for reference in references]
        + [str(source / filename) for filename in sources],
        check=True,
    )

def unpack():
    shutil.copy2(out / name, extracted / name)

def test():
    subprocess.run([str(extracted / name), str(source / "enterprise-navigation-locales.txt")], check=True, timeout=30)

{"build": build, "unpack": unpack, "test": test}[sys.argv[1]]()
