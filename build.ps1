$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$distDir = Join-Path $projectRoot "dist"
$output = Join-Path $distDir "CodexQuotaOverlay.exe"
$manifest = Join-Path $projectRoot "app.manifest"

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "C# compiler not found: $compiler"
}

& (Join-Path $projectRoot "run-tests.ps1")
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$sources = Get-ChildItem -LiteralPath (Join-Path $projectRoot "src") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

& $compiler `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    "/win32manifest:$manifest" `
    /out:$output `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& (Join-Path $projectRoot "tests\InstallerTests.ps1") -BuiltExe $output
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Output "Built $output"
