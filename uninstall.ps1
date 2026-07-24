[CmdletBinding()]
param(
    [switch]$RemoveSettings,
    [switch]$SkipStartupRegistration,
    [string]$InstallDirectory = "",
    [string]$RunKeyPath =
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run",
    [string]$RunName = "CodexQuotaOverlay"
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($InstallDirectory)) {
    $InstallDirectory = Join-Path $env:LOCALAPPDATA "CodexQuotaOverlay"
}
$targetExe = Join-Path $InstallDirectory "CodexQuotaOverlay.exe"
$settingsPath = Join-Path $InstallDirectory "settings.json"

Get-Process -Name "CodexQuotaOverlay" -ErrorAction SilentlyContinue |
    Where-Object {
        try {
            $_.Path -and [string]::Equals(
                [IO.Path]::GetFullPath($_.Path),
                [IO.Path]::GetFullPath($targetExe),
                [StringComparison]::OrdinalIgnoreCase)
        } catch {
            $false
        }
    } |
    Stop-Process -Force

if (-not $SkipStartupRegistration -and
    -not [string]::IsNullOrWhiteSpace($RunKeyPath) -and
    (Test-Path -LiteralPath $RunKeyPath)) {
    Remove-ItemProperty `
        -Path $RunKeyPath `
        -Name $RunName `
        -ErrorAction SilentlyContinue
}
if (Test-Path -LiteralPath $targetExe) {
    Remove-Item -LiteralPath $targetExe -Force
}
if ($RemoveSettings -and (Test-Path -LiteralPath $settingsPath)) {
    Remove-Item -LiteralPath $settingsPath -Force
}
if (Test-Path -LiteralPath $InstallDirectory) {
    $remaining = Get-ChildItem -Force -LiteralPath $InstallDirectory
    if ($remaining.Count -eq 0) {
        Remove-Item -LiteralPath $InstallDirectory
    }
}

Write-Output "Uninstalled. The startup entry was removed."
if (-not $RemoveSettings -and (Test-Path -LiteralPath $settingsPath)) {
    Write-Output "Settings preserved: $settingsPath"
}
