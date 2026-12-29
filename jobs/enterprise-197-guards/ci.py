import hashlib, pathlib, subprocess, os, zipfile
p=pathlib.Path(os.environ['RUNNER_TEMP'])/'win-197'
p.mkdir()
z=p/'original.zip'
with z.open('wb') as out:
    subprocess.run(['gh','api','repos/'+os.environ['GITHUB_REPOSITORY']+'/actions/artifacts/18169596028/zip'],stdout=out,check=True)
with z.open('rb') as f:
    assert hashlib.file_digest(f,'sha256').hexdigest()=='f3a2e4e0a9ecfd8b7fe5c939244999c14283042ccaf37fefb201baa9d1a54fcc'
with zipfile.ZipFile(z) as arc:
    for n in ('Enterprise-0.1.197-x64.msi','verified.json'):
        arc.extract(n,p)
os.environ.pop('GH_TOKEN',None)
os.environ.pop('PSModulePath',None)
ps=r'''
$ErrorActionPreference='Stop'
$env:PSModulePath="$PSHOME\Modules;"+$env:PSModulePath
Import-Module Microsoft.PowerShell.Utility
$msi=Get-Item .\Enterprise-0.1.197-x64.msi
$exe=Join-Path $env:LOCALAPPDATA EnterpriseWorkspace\Enterprise.exe
if(Test-Path $exe){throw 'dirty runner'}
Write-Output ("MSI "+$msi.Length+" "+(Get-FileHash $msi).Hash)
$proc=Start-Process msiexec -WindowStyle Hidden -PassThru -Wait -ArgumentList "/i $($msi.Name) /qn /norestart"
if($proc.ExitCode){throw "install $($proc.ExitCode)"}
try{
 $hash=(Get-FileHash $exe).Hash
 if($hash -ne (Get-Content verified.json -Raw|ConvertFrom-Json).files.NativeExe -or (Get-Item $exe).VersionInfo.ProductVersion -ne '0.1.197'){throw 'identity'}
 Write-Output "EXE $hash"
 $image=[IO.File]::ReadAllBytes($exe)
}finally{
 $remove=Start-Process msiexec -WindowStyle Hidden -PassThru -Wait -ArgumentList "/x $($msi.Name) /qn /norestart"
 if($remove.ExitCode -or (Test-Path $exe)){throw 'cleanup'}
}
 Add-Type -AssemblyName PresentationFramework
 $assembly=[Reflection.Assembly]::Load($image)
 $w=$assembly.GetType('Workspace',$true)
 $w.GetMethods('Instance,Static,NonPublic,Public')|Where-Object Name -match 'Skydive|Freefall|Codex.*Audio|MeetingAi|ScreenField' | ForEach-Object Name
 $method=$w.GetMethod('ScreenFieldStep',[Reflection.BindingFlags]'Static,NonPublic,Public')
 foreach($n in 0,1,2){
   $fields=@('','1. 输入：搜索',("1. 输入：搜索"+[char]10+"2. 输入：搜索框"))[$n]
   $result=$method.Invoke($null,[object[]]@([string]$fields,'在搜索框输入 春季'))
   if(!$result -or ([bool]$result.Action -ne ($n -eq 1))){throw "field $n"}
   Write-Output "PASS proposal matches=$n"
 }
 $flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
 function New-Blank([Type]$t){[Runtime.Serialization.FormatterServices]::GetUninitializedObject($t)}
 $obj=New-Blank $w
 $gate=$w.GetMethod('CanAskMeetingAi',$flags)
 $room=New-Blank ($gate.GetParameters()[0].ParameterType)
 $client=New-Blank ($w.GetField('enterprise',$flags).FieldType)
 function Set-Guard($name,$value){$w.GetField($name,$flags).SetValue($obj,$value.PSObject.BaseObject)}
 Set-Guard meeting $room
 Set-Guard enterprise $client
 $ok=@{hearing=$true;muted=$false;meetingAiAvailable=$true;meetingAiScopeAuthorized=$true;localMeetingAiAllowed=$true;meetingAiConsentUntil=[DateTime]::UtcNow.AddMinutes(1)}
 foreach($k in $ok.Keys){Set-Guard $k $ok[$k]}
 function Read-Guard([long]$r,[int]$s){$gate.Invoke($obj,@($room,$r,$s))}
 if(!(Read-Guard 0 0)){throw 'baseline'}
 if((Read-Guard 1 0) -or (Read-Guard 0 1)){throw 'stale'}
 Write-Output 'PASS revision and session change'
 foreach($k in $ok.Keys){
   if($k -eq 'meetingAiConsentUntil'){Set-Guard $k ([DateTime]::UtcNow.AddSeconds(-1))}else{Set-Guard $k (!$ok[$k])}
   if(Read-Guard 0 0){throw $k}
   Set-Guard $k $ok[$k]
   Write-Output "PASS $k"
 }

'''
(p/'qa.ps1').write_text(ps,encoding='utf-8-sig')
subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-File','qa.ps1'],cwd=p,check=True)
