$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
New-Item -ItemType Directory -Force build | Out-Null
$runtime=(Get-ChildItem "$env:windir/Microsoft.NET/assembly/GAC_MSIL/System.Runtime" -Recurse -Filter System.Runtime.dll | Select-Object -First 1).FullName
$winrt=@("/r:$runtime","/r:$fx/System.Runtime.WindowsRuntime.dll","/r:$fx/System.Runtime.InteropServices.WindowsRuntime.dll")
$winrt+=@('Windows.Media','Windows.Foundation','Windows.Storage') | ForEach-Object { "/r:$env:windir/System32/WinMetadata/$_.winmd" }
$lucide=Get-ChildItem Resources/Lucide -File | ForEach-Object { "/resource:$($_.FullName),DropIsland.Lucide.$($_.Name)" }
.\icon.ps1
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /win32manifest:app.manifest /win32icon:build\icon.ico /out:build\DropIsland.exe @refs @lucide @winrt /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll Island.cs View.cs Audio.cs Radio.cs ShelfStore.cs Shelf.cs Test.cs Version.cs
if($LASTEXITCODE){throw 'Build failed'}

& "$fx\csc.exe" /nologo /target:winexe /optimize+ /win32manifest:app.manifest /win32icon:build\icon.ico /out:build\DropIsland-Setup.exe /resource:build\DropIsland.exe,payload /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll Setup.cs Version.cs
if($LASTEXITCODE){throw 'Installer build failed'}
