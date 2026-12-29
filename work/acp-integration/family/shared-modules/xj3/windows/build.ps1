param(
    [string]$ProductVersion,
    [string]$OutputFile = (Join-Path $PSScriptRoot 'Xuanjun.exe')
)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if (-not $ProductVersion) {
    $package = Get-Content -LiteralPath 'package-native.py' -Encoding UTF8 -Raw
    $ProductVersion = [regex]::Match($package,"(?m)^version='([0-9.]+)'").Groups[1].Value
}
if ($ProductVersion -notmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or
    ($ProductVersion.Split('.') | Where-Object { [int]$_ -gt 65534 })) {
    throw 'Invalid native product version'
}
& node ../sync.cjs
if($LASTEXITCODE){exit $LASTEXITCODE}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((Get-FileHash QRCoder.net40.bin).Hash -ne '5ae2792c76262943a4e34140bbd64b2aa7d9ed5c5822680c00d9eaa322412680'){throw 'QRCoder 1.6.0 net40'}
# Keep the original flag line readable by the Enterprise and historical QA compilers.
$compilerLine = @'
& "$fx\csc.exe" /nologo /target:winexe /codepage:65001 /out:Xuanjun.exe /win32icon:Xuanjun.ico /resource:login-letter.png,loginletter /resource:pack-art.json,packart /resource:host.version,xj3host /resource:QRCoder.net40.bin,qrbin /resource:QRCoder.LICENSE.txt,qrlicense /resource:local-model.json,localmodel /resource:orbit-copy.txt,orbitcopy /resource:coast.txt,coast /resource:earth-daymap.jpg,earth /resource:earth-daymap-attribution.txt,earthcredit /resource:localized.tsv,products /resource:languages.txt,languages /resource:../../brand/xuanjun-ai-xin.png,logo /resource:../navigation.json,labels /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\WindowsBase.dll" /r:System.Xml.Linq.dll /r:System.Runtime.Serialization.dll /r:System.Security.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:"$fx\..\..\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll" Workspace.cs AcpSession.cs ChatFiles.cs Applications.cs AccountAccess.cs ServicePack.cs WorkHome.cs Analytics.cs ProjectNavigation.cs LocalNotes.cs NativeChat.cs Orbit.cs OrbitIssued.cs OrbitActivity.cs ActivityLayer.cs Connections.cs Market.cs Referral.cs Language.cs Wallet.cs CenterSession.cs
'@
$parts = $compilerLine.Trim().Split(' ')
$compiler = $parts[1].Replace('"','').Replace('$fx',$fx)
$flags = $parts | Select-Object -Skip 2 | ForEach-Object {
    if ($_ -eq '/out:Xuanjun.exe') { "/out:$OutputFile" }
    else { $_.Replace('"','').Replace('$fx',$fx) }
}
$metadata = Join-Path ([IO.Path]::GetTempPath()) ("XuanjunVersion-" + [Guid]::NewGuid().ToString('N') + '.cs')
$displayName = ([char]0x7384).ToString() + [char]0x94A7 + 'AI' + [char]0x65B0
try {
    @"
using System.Reflection;
[assembly: AssemblyTitle("$displayName")]
[assembly: AssemblyProduct("$displayName")]
[assembly: AssemblyVersion("$ProductVersion.0")]
[assembly: AssemblyFileVersion("$ProductVersion.0")]
[assembly: AssemblyInformationalVersion("$ProductVersion")]
"@ | Set-Content -LiteralPath $metadata -Encoding UTF8
    $toolLock = Join-Path $PSScriptRoot 'local-tools.json'
    if (Test-Path -LiteralPath $toolLock) {
        $flags += "/resource:$toolLock,xj.desktop.tools.json"
    }
    $enterpriseWindows = Join-Path $PSScriptRoot '../../../../../desktop-center-1219/entitlements/enterprise-windows'
    $sharedWindows = Join-Path $PSScriptRoot '../../../../../../shared-modules/xj3/windows'
    $flags += @(
        "/r:$fx/WPF/UIAutomationClient.dll",
        "/r:$fx/WPF/UIAutomationTypes.dll",
        (Join-Path $enterpriseWindows 'EnterpriseWindowActions.cs'),
        (Join-Path $enterpriseWindows 'EnterpriseWindowCapture.cs'),
        (Join-Path $sharedWindows 'DesktopAssistIntent.cs')
    )
    & $compiler @flags $metadata
    if ($LASTEXITCODE) { throw "Native compilation failed ($LASTEXITCODE)" }
    $file = Get-Item -LiteralPath $OutputFile
    $info = $file.VersionInfo
    if ($info.ProductName -cne $displayName -or $info.FileDescription -cne $displayName) { throw 'Native display name mismatch' }
    $assembly = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
    if ($info.FileVersion -ne "$ProductVersion.0" -or $info.ProductVersion -ne $ProductVersion -or
        $assembly.Version.ToString() -ne "$ProductVersion.0") { throw 'Native version mismatch' }
} finally {
    if (Test-Path -LiteralPath $metadata) { Remove-Item -LiteralPath $metadata }
}
