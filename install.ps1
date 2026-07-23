[CmdletBinding()]
param(
    [switch]$DoNotStart
)

$ErrorActionPreference = "Stop"

$sourceExe = Join-Path $PSScriptRoot "CodexQuotaOverlay.exe"
$installDirectory = Join-Path $env:LOCALAPPDATA "CodexQuotaOverlay"
$targetExe = Join-Path $installDirectory "CodexQuotaOverlay.exe"
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$runName = "CodexQuotaOverlay"

if (-not (Test-Path -LiteralPath $sourceExe)) {
    throw "CodexQuotaOverlay.exe is missing from the package."
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null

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

Copy-Item -LiteralPath $sourceExe -Destination $targetExe -Force
New-Item -Path $runKey -Force | Out-Null
Set-ItemProperty -Path $runKey -Name $runName -Value ('"{0}"' -f $targetExe)

if (-not $DoNotStart) {
    Start-Process -FilePath $targetExe
}

Write-Output "Installed: $targetExe"
Write-Output "Startup is enabled for the current Windows user."
