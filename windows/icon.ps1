Add-Type -AssemblyName System.Drawing
$bmp=New-Object Drawing.Bitmap 64,64
$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode='AntiAlias'
$black=New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#060708'))
foreach($x in 0,32){foreach($y in 0,32){$g.FillEllipse($black,$x,$y,32,32)}}
$g.FillRectangle($black,16,0,32,64)
$g.FillRectangle($black,0,16,64,32)
$g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#59efc1'))),11,24,16,16)
$g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#68baff'))),37,24,16,16)
$icon=[Drawing.Icon]::FromHandle($bmp.GetHicon())
$stream=[IO.File]::Create("$PSScriptRoot\build\icon.ico")
$icon.Save($stream)
$stream.Dispose()
$g.Dispose()
$bmp.Dispose()
