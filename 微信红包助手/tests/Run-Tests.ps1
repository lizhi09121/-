# Windows PowerShell 5.1 on Windows x64. No interaction with Weixin.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $net 'csc.exe'
$wpf = Join-Path $net 'WPF'
$exe = Join-Path $root '微信红包助手.exe'
$visual = Join-Path $root '源码\Visual.cs'
$scriptFile = Join-Path $root '程序\monitor.ps1'
$outputDir = Join-Path $root 'artifacts\tests'
if (-not (Test-Path -LiteralPath $exe)) { throw '请先在项目根目录运行 .\源码\Build.ps1' }
$tokens = $null
$errorsFound = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($scriptFile, [ref]$tokens, [ref]$errorsFound)
if ($errorsFound.Count -gt 0) { throw $errorsFound[0].Message }
$hash = (Get-FileHash -LiteralPath $scriptFile -Algorithm SHA256).Hash
if (-not ([IO.File]::ReadAllText((Join-Path $root '源码\BuildInfo.cs'))).Contains($hash)) { throw '脚本与构建记录不一致，请重新构建。' }
Write-Output 'PASS monitor.ps1 syntax and build hash'
[void][IO.Directory]::CreateDirectory($outputDir)
Push-Location -LiteralPath $outputDir
try {
    foreach ($test in @('CardTests','DetailTests','RelativeTests','TimingTests','SimTiming','HeaderCheck')) {
        $target = Join-Path $outputDir ($test + '.exe')
        $src = Join-Path $PSScriptRoot ($test + '.cs')
        $flags = @('/nologo','/platform:x64','/codepage:65001',"/out:$target")
        if ($test -eq 'HeaderCheck') {
            & $csc @flags "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\WindowsBase.dll" "/reference:$net\System.Xaml.dll" $src
        } else {
            & $csc @flags /reference:System.Drawing.dll $src $visual
        }
        if ($LASTEXITCODE -ne 0) { throw "Compilation failed in $test" }
        if ($test -eq 'HeaderCheck') { & $target $exe } else { & $target }
        if ($LASTEXITCODE -ne 0) { throw "Failed in $test" }
        Write-Output "PASS $test"
    }
} finally { Pop-Location }
Write-Output 'All 6 offline test programs passed.'
