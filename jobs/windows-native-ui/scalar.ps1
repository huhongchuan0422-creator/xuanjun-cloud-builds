# Check scalar COM reads against a disposable table. No package is installed.
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows'){throw 'Hosted Windows required'}
$installer=New-Object -ComObject WindowsInstaller.Installer
$name=Join-Path $env:XJ_WORK ('property-test-'+$PID+'.idb')
$db=$installer.OpenDatabase($name,3)
function Invoke-MetadataStatement([string]$stmt){
    $v=$db.OpenView($stmt)
    [void]$v.Execute()
    [void]$v.Close()
}
Invoke-MetadataStatement 'CREATE TABLE `Property` (`Property` CHAR(72) NOT NULL, `Value` CHAR(0) NOT NULL PRIMARY KEY `Property`)'
Invoke-MetadataStatement "INSERT INTO ``Property`` (``Property``,``Value``) VALUES ('ProductVersion','1.2.3')"
$id=[guid]::NewGuid().ToString('B')
Invoke-MetadataStatement "INSERT INTO ``Property`` (``Property``,``Value``) VALUES ('UpgradeCode','$id')"
  function Read-InstallerValue([string]$Query){
    $v=$db.OpenView($Query)
    [void]$v.Execute()
    $r=$v.Fetch()
    if(!$r){throw "Installer metadata missing"}
    $value=[string]$r.StringData(1)
    [void]$v.Close()
    if([string]::IsNullOrWhiteSpace($value)){throw "Blank installer value"}
    return $value
  }

$version=Read-InstallerValue "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='ProductVersion'"
$upgrade=Read-InstallerValue "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='UpgradeCode'"
if($version -isnot [string] -or $version -ne '1.2.3' -or $upgrade -isnot [string] -or [guid]$upgrade -ne [guid]$id){throw 'Non-scalar property'}
$rejected=$false
try{[void](Read-InstallerValue "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='Missing'")}catch{if($_.Exception.Message -eq 'Installer metadata missing'){$rejected=$true}}
if(!$rejected){throw 'Missing property not rejected'}
Write-Output "MSI_SCALAR_PASS $($PSVersionTable.PSVersion.ToString())"
