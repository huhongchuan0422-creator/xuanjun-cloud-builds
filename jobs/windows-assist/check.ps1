$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($env:HOST_KIND -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows'){throw 'Hosted Windows only'}
Set-Location $PSScriptRoot
$dest=Join-Path $env:RUNNER_TEMP 'assist-receipt'
New-Item -ItemType Directory -Path $dest -Force | Out-Null
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$speech=Get-ChildItem -LiteralPath "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter System.Speech.dll -File -Recurse | Select-Object -First 1 -ExpandProperty FullName
if(-not $speech){throw 'Windows Speech reference unavailable'}
$files=Get-ChildItem -File | Sort-Object Name | ForEach-Object { @{ name=$_.Name; bytes=$_.Length; sha256=(Get-FileHash -LiteralPath $_.FullName).Hash } }
$files | ConvertTo-Json | Set-Content -Encoding utf8 "$dest\sources.json"
& "$fx\csc.exe" /nologo /codepage:65001 "/out:$env:RUNNER_TEMP\Checks.exe" /r:System.Xaml.dll /r:System.Web.Extensions.dll "/r:$speech" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" DesktopAssistIntent.cs EnterpriseWindowActions.cs EnterpriseWindowCapture.cs DesktopSkydive.cs FreefallWindowBridge.cs WpfPreviewFixture.cs EnterpriseScreenConsent.cs WindowCommands.cs Harness.cs
& "$fx\csc.exe" /nologo /codepage:65001 "/out:$env:RUNNER_TEMP\Decision.exe" CheckControlIntent.cs
& "$env:RUNNER_TEMP\Decision.exe" "$env:RUNNER_TEMP\Checks.exe" | Tee-Object -FilePath "$dest\decision.log"
& "$env:RUNNER_TEMP\Checks.exe" | Tee-Object -FilePath "$dest\os.log"
Write-Output "Harness bytes=$((Get-Item "$env:RUNNER_TEMP\Checks.exe").Length) SHA256=$((Get-FileHash "$env:RUNNER_TEMP\Checks.exe").Hash)"
