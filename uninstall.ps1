[CmdletBinding()]
param(
    [switch]$RemoveSettings
)

$ErrorActionPreference = "Stop"

$installDirectory = Join-Path $env:LOCALAPPDATA "CodexQuotaOverlay"
$targetExe = Join-Path $installDirectory "CodexQuotaOverlay.exe"
$settingsPath = Join-Path $installDirectory "settings.json"
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$runName = "CodexQuotaOverlay"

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

if (Test-Path -LiteralPath $runKey) {
    Remove-ItemProperty -Path $runKey -Name $runName -ErrorAction SilentlyContinue
}
if (Test-Path -LiteralPath $targetExe) {
    Remove-Item -LiteralPath $targetExe -Force
}
if ($RemoveSettings -and (Test-Path -LiteralPath $settingsPath)) {
    Remove-Item -LiteralPath $settingsPath -Force
}
if (Test-Path -LiteralPath $installDirectory) {
    $remaining = Get-ChildItem -Force -LiteralPath $installDirectory
    if ($remaining.Count -eq 0) {
        Remove-Item -LiteralPath $installDirectory
    }
}

Write-Output "Uninstalled. The startup entry was removed."
if (-not $RemoveSettings -and (Test-Path -LiteralPath $settingsPath)) {
    Write-Output "Settings preserved: $settingsPath"
}
