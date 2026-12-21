$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$verify=Join-Path $PSScriptRoot 'package-check'
[void][IO.Directory]::CreateDirectory($verify)
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path ../outputs/PulsePanel-Setup-2.0.exe).Path)
$stream=$asm.GetManifestResourceStream('payload')
$file=[IO.File]::Create("$verify\extracted.msi")
try{$stream.CopyTo($file)}finally{$file.Dispose();$stream.Dispose()}
if((Get-FileHash "$verify\extracted.msi").Hash -ne (Get-FileHash PulsePanel.msi).Hash){throw 'Installer resource mismatch'}
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MsiCheck {
 [DllImport("msi",CharSet=CharSet.Unicode)] public static extern uint MsiOpenDatabase(string path, IntPtr mode,out uint db);
 [DllImport("msi",CharSet=CharSet.Unicode)] public static extern uint MsiDatabaseOpenView(uint db,string sql,out uint view);
 [DllImport("msi")] public static extern uint MsiViewExecute(uint view,uint arg);
 [DllImport("msi")] public static extern uint MsiViewFetch(uint view,out uint record);
 [DllImport("msi")] public static extern uint MsiRecordReadStream(uint record,uint field,[Out]byte[] buffer,ref uint count);
 [DllImport("msi")] public static extern uint MsiCloseHandle(uint handle);
}
'@
function Check($code){if($code -ne 0){throw "Installer validation returned $code"}}
$db=[uint32]0;$view=[uint32]0;$record=[uint32]0
Check ([MsiCheck]::MsiOpenDatabase("$verify\extracted.msi",[IntPtr]::Zero,[ref]$db))
Check ([MsiCheck]::MsiDatabaseOpenView($db,"SELECT Data FROM _Streams WHERE Name='payload.cab'",[ref]$view))
Check ([MsiCheck]::MsiViewExecute($view,0))
Check ([MsiCheck]::MsiViewFetch($view,[ref]$record))
$buf=New-Object byte[] 8192
$f=[IO.File]::Create("$verify\from-installer.cab")
try{do{$count=[uint32]$buf.Length;Check ([MsiCheck]::MsiRecordReadStream($record,1,$buf,[ref]$count));$f.Write($buf,0,$count)}while($count -gt 0)}finally{$f.Dispose()}
foreach($h in @($record,$view,$db)){[void][MsiCheck]::MsiCloseHandle($h)}
[void][IO.Directory]::CreateDirectory("$verify\app")
& expand.exe "$verify\from-installer.cab" "$verify\app\PulsePanel.exe"
if((Get-FileHash "$verify\app\PulsePanel.exe").Hash -ne (Get-FileHash PulsePanel.exe).Hash){throw 'Installed executable mismatch'}
$p=Start-Process -FilePath "$verify\app\PulsePanel.exe" -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(40000) -or $p.ExitCode -ne 0){throw 'Installed app smoke test failed'}
"Embedded MSI and cabinet verified. Extracted app passed its startup test."
Get-Item ../outputs/PulsePanel-Setup-2.0.exe | Format-List FullName,Length
Get-FileHash ../outputs/PulsePanel-Setup-2.0.exe | Format-List Hash


