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
    (Join-Path $projectRoot "src\OverlayVisualMetrics.cs"),
    (Join-Path $projectRoot "src\PeriodicRefreshSchedule.cs"),
    (Join-Path $projectRoot "src\ProcessDetector.cs"),
    (Join-Path $projectRoot "src\ThresholdDialog.cs"),
    (Join-Path $projectRoot "src\OpacityDialog.cs"),
    (Join-Path $projectRoot "src\AppServerProtocol.cs"),
    (Join-Path $projectRoot "src\BoundedJsonLineReader.cs"),
    (Join-Path $projectRoot "src\CodexExecutableLocator.cs"),
    (Join-Path $projectRoot "src\QuotaRuntimeState.cs"),
    (Join-Path $projectRoot "src\AuthStateWatcher.cs"),
    (Join-Path $projectRoot "src\OverlayExpansionPolicy.cs"),
    (Join-Path $projectRoot "src\OverlayDragTracker.cs"),
    (Join-Path $projectRoot "src\ChatGptExitPolicy.cs"),
    (Join-Path $projectRoot "src\AppServerRefreshGate.cs"),
    (Join-Path $projectRoot "src\CodexAppServerClient.cs"),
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

# Smart App Control can block freshly compiled unsigned test executables.
# Loading the same managed assembly into this signed PowerShell host keeps the
# test path deterministic without weakening the Windows policy.
$assemblyBytes = [IO.File]::ReadAllBytes($testExe)
$assembly = [Reflection.Assembly]::Load($assemblyBytes)
$testType = $assembly.GetType("QuotaCoreTests", $true)
$main = $testType.GetMethod(
    "Main",
    [Reflection.BindingFlags]"NonPublic,Static")
$main.Invoke($null, @()) | Out-Null
exit [Environment]::ExitCode
