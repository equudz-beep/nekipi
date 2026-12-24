# Builds the app and its installer (output: parent folder). The name is set in Lang.cs
param([string]$Keep) # -Keep: also copy the unpacked app to this folder
$ErrorActionPreference='Stop'; $r=$PSScriptRoot; $csc=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1; if(!$csc){throw 'Visual Studio or Build Tools not found'}
$n=[regex]::Match([IO.File]::ReadAllText("$r\Lang.cs"),' Exe = "([^"]+)\.exe"').Groups[1].Value; if(!$n){throw 'name'}
$t=Join-Path $env:TEMP ('lwbuild-'+[guid]::NewGuid()); $null=mkdir "$t\p"
$c='/nologo','/platform:x64','/optimize','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:Microsoft.CSharp.dll','/r:System.Web.Extensions.dll'
if(!(Test-Path "$r\app.ico")){ & $csc @c "/out:$t\icon.exe" "$r\setup\icon.cs"; & "$t\icon.exe" "$r\app.ico" }
& $csc @c /target:winexe "/win32icon:$r\app.ico" "/win32manifest:$r\app.manifest" "/r:$r\lib\LibreHardwareMonitorLib.dll" /r:System.Management.dll "/resource:$r\lang.txt,lang.txt" "/out:$t\p\$n.exe" (Get-ChildItem "$r\*.cs" | % FullName); if($LASTEXITCODE){throw 'app'}
Copy-Item "$r\lib\*.dll","$r\lib\*.exe" "$t\p"; Copy-Item "$r\lib\app.config" "$t\p\$n.exe.config"; Get-ChildItem $r -Filter *.txt | ? Name -ne lang.txt | Copy-Item -Destination "$t\p"
Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory("$t\p","$t\payload.zip",'Optimal',$false,[Text.Encoding]::UTF8)
& $csc @c /target:winexe "/win32icon:$r\app.ico" "/win32manifest:$r\setup\setup.manifest" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$t\payload.zip,payload.zip" "/resource:$r\setup\PawnIO_setup.exe,driver.exe" "/out:$(Split-Path $r)\$n-Setup.exe" "$r\setup\Setup.cs" "/resource:$r\lang.txt,lang.txt" "$r\Ui.cs" "$r\Desk.cs" "$r\Lang.cs"; if($LASTEXITCODE){throw 'setup'}
if($Keep){ $null=mkdir $Keep -Force; Copy-Item "$t\p\*" $Keep -Force }
Remove-Item $t -Recurse
