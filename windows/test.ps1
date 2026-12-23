$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($name in 'DropIsland','DropIsland-Setup'){
    $p=Start-Process ".\build\$name.exe" --test -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(60000)){throw "$name timed out"}
    $p.Refresh()
    if($p.ExitCode -ne 0){Get-Content test.log; throw "$name failed"}
    Write-Output "$name PASS"
}
Get-Content test.log
