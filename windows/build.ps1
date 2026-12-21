$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
New-Item -ItemType Directory -Force build | Out-Null
.\icon.ps1
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /win32manifest:app.manifest /win32icon:build\icon.ico /out:build\DropIsland.exe @refs /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll Island.cs View.cs Test.cs
if($LASTEXITCODE){throw 'Build failed'}

& "$fx\csc.exe" /nologo /target:winexe /optimize+ /win32manifest:app.manifest /win32icon:build\icon.ico /out:build\DropIsland-Setup.exe /resource:build\DropIsland.exe,payload /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}

