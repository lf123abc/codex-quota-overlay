param(
    [Parameter(Mandatory = $true)]
    [string]$BuiltExe
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent (
    Split-Path -Parent $MyInvocation.MyCommand.Path)
$testRoot = Join-Path ([IO.Path]::GetTempPath()) (
    "CodexQuotaOverlayInstallerTests\" +
    [Guid]::NewGuid().ToString("N"))
$packageDirectory = Join-Path $testRoot "package"
$installDirectory = Join-Path $testRoot "app"

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

try {
    New-Item -ItemType Directory -Path $packageDirectory -Force |
        Out-Null
    Copy-Item -LiteralPath $BuiltExe -Destination (
        Join-Path $packageDirectory "CodexQuotaOverlay.exe")
    Copy-Item -LiteralPath (
        Join-Path $projectRoot "install.ps1") -Destination (
        Join-Path $packageDirectory "install.ps1")

    $output = @(& powershell.exe `
        -NoProfile `
        -ExecutionPolicy Bypass `
        -File (Join-Path $packageDirectory "install.ps1") `
        -InstallDirectory $installDirectory `
        -SkipStartupRegistration `
        -DoNotStart 2>&1)
    Assert-True ($LASTEXITCODE -eq 0) (
        "Packaged installer failed: " +
        ($output -join [Environment]::NewLine))

    $installedExe = Join-Path $installDirectory (
        "CodexQuotaOverlay.exe")
    Assert-True (Test-Path -LiteralPath $installedExe) (
        "Installed executable is missing.")

    $settingsPath = Join-Path $installDirectory "settings.json"
    Set-Content -LiteralPath $settingsPath -Value "{}" -Encoding UTF8
    & (Join-Path $projectRoot "uninstall.ps1") `
        -InstallDirectory $installDirectory `
        -SkipStartupRegistration
    Assert-True (-not (Test-Path -LiteralPath $installedExe)) (
        "Uninstaller did not remove the executable.")
    Assert-True (Test-Path -LiteralPath $settingsPath) (
        "Uninstaller did not preserve settings by default.")

    & (Join-Path $projectRoot "uninstall.ps1") `
        -InstallDirectory $installDirectory `
        -SkipStartupRegistration `
        -RemoveSettings
    Assert-True (-not (Test-Path -LiteralPath $settingsPath)) (
        "Uninstaller did not remove settings when requested.")
    Write-Output (
        "PASS isolated package install and uninstall preserve defaults")
}
finally {
    $resolvedTemp = [IO.Path]::GetFullPath(
        [IO.Path]::GetTempPath())
    $resolvedTest = [IO.Path]::GetFullPath($testRoot)
    if ($resolvedTest.StartsWith(
        $resolvedTemp,
        [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $resolvedTest)) {
        Remove-Item -LiteralPath $resolvedTest -Recurse -Force
    }
}
