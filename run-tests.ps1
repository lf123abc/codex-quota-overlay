$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$artifactDir = Join-Path $projectRoot "artifacts"
$testExe = Join-Path $artifactDir "CodexQuotaOverlay.Tests.exe"

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "C# compiler not found: $compiler"
}

New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null

$sources = @(
    (Join-Path $projectRoot "src\Models.cs"),
    (Join-Path $projectRoot "src\QuotaParser.cs"),
    (Join-Path $projectRoot "src\SessionScanner.cs"),
    (Join-Path $projectRoot "src\SessionWatcher.cs"),
    (Join-Path $projectRoot "src\SettingsStore.cs"),
    (Join-Path $projectRoot "src\QuotaPresentation.cs"),
    (Join-Path $projectRoot "src\OverlayPalette.cs"),
    (Join-Path $projectRoot "src\PeriodicRefreshSchedule.cs"),
    (Join-Path $projectRoot "src\ProcessDetector.cs"),
    (Join-Path $projectRoot "src\ThresholdDialog.cs"),
    (Join-Path $projectRoot "tests\QuotaCoreTests.cs")
) | Where-Object { Test-Path -LiteralPath $_ }

& $compiler `
    /nologo `
    /target:exe `
    /out:$testExe `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    $sources
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $testExe
exit $LASTEXITCODE
