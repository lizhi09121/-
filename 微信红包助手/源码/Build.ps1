param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$base=Split-Path $PSScriptRoot -Parent
$worker=Join-Path $base '程序\monitor.ps1'
$hash=(Get-FileHash -LiteralPath $worker -Algorithm SHA256).Hash
$code='static class BuildInfo {public const string Hash="'+$hash+'";}'
[System.IO.File]::WriteAllText((Join-Path $PSScriptRoot 'BuildInfo.cs'),$code)
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf=Join-Path $net 'WPF'
Add-Type -AssemblyName System.Drawing
$bmp=New-Object System.Drawing.Bitmap 64,64
$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode='AntiAlias'
$p=New-Object Drawing.Drawing2D.GraphicsPath
$p.AddArc(3,3,24,24,180,90);$p.AddArc(37,3,24,24,270,90);$p.AddArc(37,37,24,24,0,90);$p.AddArc(3,37,24,24,90,90);$p.CloseFigure()
$r=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(222,50,44))
$y=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255,218,133))
$g.FillPath($r,$p)
$g.DrawBezier((New-Object Drawing.Pen $y,3),4,17,18,35,46,35,60,17)
$g.FillEllipse($y,20,18,24,24)
$g.FillRectangle($r,28,26,8,8)
$ico=[Drawing.Icon]::FromHandle($bmp.GetHicon())
$stream=[IO.File]::Create((Join-Path $PSScriptRoot 'app.ico'))
$ico.Save($stream);$stream.Close();$g.Dispose();$bmp.Dispose()
$flags=@('/nologo','/target:winexe','/optimize+','/codepage:65001','/platform:x64','/win32icon:app.ico','/resource:View.xaml,View.xaml',"/reference:$wpf\PresentationCore.dll","/reference:$wpf\PresentationFramework.dll","/reference:$wpf\WindowsBase.dll","/reference:$net\System.Xaml.dll")
if($Test){$flags+='/define:TEST'}
& "$net\csc.exe" @flags "/out:$base\微信红包助手.exe" /reference:System.Drawing.dll App.cs BuildInfo.cs Visual.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
} finally { Pop-Location }
