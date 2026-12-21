$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Security.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /resource:GeminiNotice.txt,GeminiNotice /win32manifest:Panel.manifest /out:PulsePanel.exe /win32icon:brand.ico /resource:brand.png,brand /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:System.Threading.Tasks.dll /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll "/r:$env:windir\System32\WinMetadata\Windows.Devices.winmd" "/r:$env:windir\System32\WinMetadata\Windows.Foundation.winmd" "/r:$env:windir\System32\WinMetadata\Windows.UI.winmd" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll Panel.cs Programs.cs Hardware.cs Files.cs Devices.cs Wipe.cs InputTools.cs InputPages.cs Gemini.cs WindowsAssistant.cs Charts.cs Profiles.cs Offline.cs LocalAssistant.cs Membership.cs Insights.cs Storage.cs
if($LASTEXITCODE){throw "Panel compilation failed"}
& makecab.exe PulsePanel.exe payload.cab | Out-Null
if($LASTEXITCODE){throw "Cabinet creation failed"}
$guid='{1850F9DF-3624-459F-BD69-252212A7D0BC}'
$inst=New-Object -ComObject WindowsInstaller.Installer
$db=$inst.OpenDatabase("$PSScriptRoot\PulsePanel.msi",3)
function Table($name,$columns,$types,$keys,$rows){
  $data=@($columns,$types,("$name|"+$keys)) + $rows
  $data=($data -join [Environment]::NewLine).Replace('|', [char]9)+[Environment]::NewLine
  [IO.File]::WriteAllText("$PSScriptRoot\$name.idt",$data,[Text.Encoding]::ASCII)
  $db.Import($PSScriptRoot,"$name.idt")
}
Table Property 'Property|Value' 's72|l0' 'Property' @("ProductCode|$guid",'ProductLanguage|1033','ProductName|Pulse Panel','ProductVersion|2.0.0','Manufacturer|Pulse Panel','ALLUSERS|1','ARPNOMODIFY|1','SecureCustomProperties|PREVIOUSVERSIONS','UpgradeCode|{BC28B877-B924-4796-8DDF-C1AF7F1D948E}')
Table Upgrade 'UpgradeCode|VersionMin|VersionMax|Language|Attributes|Remove|ActionProperty' 's38|S20|S20|S255|i4|S255|s72' 'UpgradeCode|VersionMin|VersionMax|Language|Attributes' @('{BC28B877-B924-4796-8DDF-C1AF7F1D948E}||2.0.0||0||PREVIOUSVERSIONS')
Table Directory 'Directory|Directory_Parent|DefaultDir' 's72|S72|l255' 'Directory' @('TARGETDIR||SourceDir','ProgramFiles64Folder|TARGETDIR|.','INSTALLDIR|ProgramFiles64Folder|Pulse Panel','ProgramMenuFolder|TARGETDIR|.')
Table Feature 'Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes' 's38|S38|L64|L255|I2|i2|S72|i2' 'Feature' @('Main||Pulse Panel||1|1|INSTALLDIR|0')
Table Component 'Component|ComponentId|Directory_|Attributes|Condition|KeyPath' 's72|S38|s72|i2|S255|S72' 'Component' @('PanelComponent|{2E85C361-84D0-4D1D-B709-91540685E0BF}|INSTALLDIR|256||PulsePanel.exe')
Table FeatureComponents 'Feature_|Component_' 's38|s72' 'Feature_|Component_' @('Main|PanelComponent')
$size=(Get-Item PulsePanel.exe).Length
Table File 'File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence' 's72|s72|l255|i4|S72|S20|I2|i4' 'File' @("PulsePanel.exe|PanelComponent|PulsePanel.exe|$size|||512|1")
Table Media 'DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source' 'i2|i4|L64|S255|S32|S72' 'DiskId' @('1|1||#payload.cab||')
Table Shortcut 'Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir' 's72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72' 'Shortcut' @('StartShortcut|ProgramMenuFolder|Pulse Panel|PanelComponent|[#PulsePanel.exe]||Open Pulse Panel||||1|INSTALLDIR')
Table InstallExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' @('FindRelatedProducts||25','RemoveExistingProducts|PREVIOUSVERSIONS|1520','CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500','ProcessComponents||1600','UnpublishFeatures||1800','RemoveShortcuts||3200','RemoveFiles||3500','InstallFiles||4000','CreateShortcuts||4500','RegisterUser||6000','RegisterProduct||6100','PublishFeatures||6300','PublishProduct||6400','InstallFinalize||6600')
Table AdminExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' 'Action' @('CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500','InstallAdminPackage||3900','InstallFiles||4000','InstallFinalize||6600')
$view=$db.OpenView('SELECT * FROM _Streams')
$record=$inst.CreateRecord(2)
$record.StringData(1)='payload.cab'
$record.SetStream(2,"$PSScriptRoot\payload.cab")
$view.Execute()
$view.Modify(1,$record)
$view.Close()
$sum=$db.SummaryInformation(20)
$sum.Property(2)='Installation Database'
$sum.Property(3)='Pulse Panel'
$sum.Property(7)='x64;1033'
$sum.Property(9)=[guid]::NewGuid().ToString('B').ToUpperInvariant()
$sum.Property(14)=200
$sum.Property(15)=2
$sum.Persist()
$db.Commit()
foreach($com in @($sum,$view,$record,$db,$inst)){[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($com)}
& $csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /win32icon:brand.ico /resource:PulsePanel.msi,payload /out:..\outputs\PulsePanel-Setup-2.0.exe Setup.cs
if($LASTEXITCODE){throw "Setup compilation failed"}


