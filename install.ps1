[CmdletBinding()]
param(
    [switch]$DoNotStart,
    [switch]$SkipStartupRegistration,
    [string]$SourceExe = "",
    [string]$InstallDirectory = "",
    [string]$RunKeyPath =
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run",
    [string]$RunName = "CodexQuotaOverlay"
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($SourceExe)) {
    $SourceExe = Join-Path $PSScriptRoot "CodexQuotaOverlay.exe"
}
if ([string]::IsNullOrWhiteSpace($InstallDirectory)) {
    $InstallDirectory = Join-Path $env:LOCALAPPDATA "CodexQuotaOverlay"
}
$targetExe = Join-Path $InstallDirectory "CodexQuotaOverlay.exe"

if (-not (Test-Path -LiteralPath $SourceExe -PathType Leaf)) {
    throw "CodexQuotaOverlay.exe is missing from the package."
}

New-Item -ItemType Directory -Force -Path $InstallDirectory | Out-Null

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

Copy-Item -LiteralPath $SourceExe -Destination $targetExe -Force
if (-not $SkipStartupRegistration -and
    -not [string]::IsNullOrWhiteSpace($RunKeyPath)) {
    New-Item -Path $RunKeyPath -Force | Out-Null
    Set-ItemProperty `
        -Path $RunKeyPath `
        -Name $RunName `
        -Value ('"{0}"' -f $targetExe)
}

if (-not $DoNotStart) {
    Start-Process -FilePath $targetExe
}

Write-Output "Installed: $targetExe"
Write-Output "Startup is enabled for the current Windows user."
