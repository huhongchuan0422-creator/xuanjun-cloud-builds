import os, subprocess, sys, hashlib, json, zipfile
from pathlib import Path
pins={
"enterprise":("a268bd896d33c3721c38620ae36e99bf7cf1eb4c",52607034801,18178959972,289230848,"bf91c158a9681d0c65af74bb23b306d8b9dccefa086b06676b5c4fc6b5e6b908","EnterpriseWorkspace/Enterprise.exe","13fc20bad35524fa2a83cbfaa415cf32f4c164c80fe7b9d7f7eea330d12328d2"),
"general":("79cb09366ed7ab5d902bb74c909b7897ff1fce6b",52607040342,18181256753,647188480,"25689163068c8d87808614da2f89207b78887d78d066053c55f8759cc9058247","XuanjunNativePreview/Xuanjun.exe","0fbe1e3591217d466bee097d9d793d33b5f1823ed986fb230d60b8393bc57e97")}
revision,run,asset,length,pin,relative,exe_sha=pins[sys.argv[1]]
assert os.environ["RUNNER_ENVIRONMENT"]=="github-hosted"
def sha(p):
 with p.open('rb') as f:return hashlib.file_digest(f,"sha256").hexdigest()
url="repos/"+os.environ["GITHUB_REPOSITORY"]+"/actions/artifacts/"+str(asset)
info=json.loads(subprocess.check_output(["gh","api",url]))
assert info["workflow_run"]["head_sha"]==revision and info["workflow_run"]["id"]==run
os.chdir(os.environ["RUNNER_TEMP"])
z=Path("legal-archive.zip")
with z.open("xb") as f:subprocess.run(["gh","api",url+"/zip"],stdout=f,check=True)
os.environ.pop("GH_TOKEN",None)
os.environ.pop("PSModulePath",None)
assert info["digest"]=="sha256:"+sha(z)
with zipfile.ZipFile(z) as a:
 m,=[n for n in a.namelist() if n.lower().endswith('.msi')]
 assert Path(m).name==m
 msi=Path(a.extract(m))
assert msi.stat().st_size==length and sha(msi)==pin
exe=Path(os.environ['LOCALAPPDATA'])/relative
assert not exe.exists()
def install(op):
 subprocess.run(["msiexec.exe",op,str(msi),"/qn","/norestart"],check=True)
ps=r'''
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.Encoding]::UTF8
Set-DisplayResolution -Width 1600 -Height 900 -Force
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Pointer {
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(int f,int x,int y,int d,UIntPtr e);
}
"@
function Nodes {
 $top=[Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,[Windows.Automation.Condition]::TrueCondition)
 foreach($w in $top){
   if($w.Current.ProcessId -ne $app.Id){continue}
   foreach($el in $w.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)){
     if(!$el.Current.IsOffscreen -and !$el.Current.IsPassword){$el}
   }
 }
}
function Press-Target($el) {
 $rect=$el.Current.BoundingRectangle
 $x=[int]($rect.X+$rect.Width/2);$y=[int]($rect.Y+$rect.Height/2)
 if(!$el.Current.IsEnabled -or $rect.Width -le 0 -or $rect.Height -le 0){throw 'disabled'}
 if(![Pointer]::SetCursorPos($x,$y)){throw 'pointer'}
 Start-Sleep -Milliseconds 200
 $hit=[Windows.Automation.AutomationElement]::FromPoint([Windows.Point]::new($x,$y))
 if($hit.Current.ProcessId -ne $app.Id){throw 'wrong owner'}
 [Pointer]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
 [Pointer]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
 [void][Pointer]::SetCursorPos(1,1)
 Start-Sleep -Milliseconds 850
}
$app=Start-Process $args[0] -WorkingDirectory (Split-Path $args[0]) -PassThru
try{
 for($n=0;$n -lt 40;$n++){
   Start-Sleep -Seconds 1
   if($app.HasExited){throw 'exit before login'}
   $all=@(Nodes)
   if($all.Current.Name -contains '用户协议' -and $all.Current.Name -contains '隐私政策'){break}
 }
 foreach($name in '用户协议','隐私政策'){
   $all=@(Nodes)
   $link=$all|Where-Object {$_.Current.Name -eq $name}|Select-Object -First 1
   if(!$link){throw 'missing link'}
   $r=$link.Current.BoundingRectangle
   $bmp=[Drawing.Bitmap]::new([int]$r.Width,[int]$r.Height)
   $g=[Drawing.Graphics]::FromImage($bmp)
   $g.CopyFromScreen([int]$r.Left,[int]$r.Top,0,0,$bmp.Size)
   $count=0
   for($y=0;$y -lt $bmp.Height;$y++){for($x=0;$x -lt $bmp.Width;$x++){if(($bmp.GetPixel($x,$y).ToArgb() -band 0xffffff) -eq 0x1452a5){$count++}}}
   $g.Dispose();$bmp.Dispose()
   Write-Output "LINK $name box=$r expected-color-count=$count"
   Press-Target $link
   $open=@(Nodes)
   $close=$open|Where-Object {$_.Current.Name -in @('×','关闭','关闭窗口','关闭阅读','关闭阅读窗口') -or $_.Current.AutomationId -eq 'NoticeClose'}|Select-Object -First 1
   $marker=if($name -eq '用户协议'){'交付边界|实际服务边界'}else{'数据范围|明确目的'}
   if(!$close -or !($open.Current.Name -match $marker)){throw "reader not confirmed close=$([bool]$close) controls=$($open.Count)"}
   Press-Target $close
   $back=@(Nodes)
   if($back.Current.Name -match $marker -or !($back.Current.Name -contains $name)){throw 'return'}
   Write-Output "PASS $name open content and close"
 }
}finally{if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(3000)){Stop-Process -Id $app.Id -Force}}}
'''
install('/i')
try:
 assert sha(exe)==exe_sha
 print("PIN",length,pin,exe_sha,flush=True)
 Path("legal-probe.ps1").write_text(ps,encoding="utf-8-sig")
 subprocess.run(["powershell.exe","-NoProfile","-NonInteractive","-File","legal-probe.ps1",str(exe)],check=True,timeout=125)
finally:
 install('/x')
 assert not exe.exists()
 print("REMOVED")
