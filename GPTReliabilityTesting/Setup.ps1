[CmdletBinding()]
param(
    [string]$PythonExe = "",
    [switch]$RecreateVenv,
    [switch]$OfflineOnly
)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot

function Invoke-Checked {
    param([string]$Exe, [string[]]$Arguments)
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Command failed (exit $LASTEXITCODE): $Exe $($Arguments -join ' ')" }
}

try {
    Write-Host "GPT Reliability Testing - Windows setup" -ForegroundColor Cyan
    $versionCheck = "import sys; sys.exit(0 if sys.version_info >= (3, 10) else 1)"
    $candidates = @()
    if ($PythonExe) {
        $candidates += @{ Exe = $PythonExe; Prefix = @() }
    } else {
        $py = Get-Command py.exe -ErrorAction SilentlyContinue
        if ($py) { $candidates += @{ Exe = $py.Source; Prefix = @('-3') } }
        $python = Get-Command python.exe -ErrorAction SilentlyContinue
        if ($python) { $candidates += @{ Exe = $python.Source; Prefix = @() } }
    }
    $chosen = $null
    foreach ($candidate in $candidates) {
        try {
            $probeArgs = @($candidate.Prefix) + @('-c', $versionCheck)
            & $candidate.Exe @probeArgs 2>$null
            if ($LASTEXITCODE -eq 0) { $chosen = $candidate; break }
        } catch { }
    }
    if (-not $chosen) {
        throw 'Python 3.10+ was not found. Install 64-bit Python (3.11 or newer recommended), enable its launcher/PATH option, reopen this window and rerun Setup.cmd. Alternatively use -PythonExe with the full path to python.exe.'
    }
    $venv = Join-Path $PSScriptRoot '.venv'
    if ($RecreateVenv -and (Test-Path -LiteralPath $venv)) {
        Write-Host 'Removing only the project-local .venv folder...'
        Remove-Item -LiteralPath $venv -Recurse -Force
    }
    $venvPython = Join-Path $venv 'Scripts\python.exe'
    if (-not (Test-Path -LiteralPath $venvPython)) {
        $createArgs = @($chosen.Prefix) + @('-m', 'venv', $venv)
        Invoke-Checked -Exe $chosen.Exe -Arguments $createArgs
    }
    Invoke-Checked -Exe $venvPython -Arguments @('-c', $versionCheck)
    if (-not $OfflineOnly) {
        Invoke-Checked -Exe $venvPython -Arguments @('-m', 'pip', 'install', '--upgrade', 'pip')
        Invoke-Checked -Exe $venvPython -Arguments @('-m', 'pip', 'install', '-r', (Join-Path $PSScriptRoot 'requirements.txt'))
        $freeze = & $venvPython -m pip freeze
        if ($LASTEXITCODE -ne 0) { throw 'Could not record installed package versions.' }
        $utf8 = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'requirements.installed.txt'), [string[]]$freeze, $utf8)
    } else {
        Write-Host 'OfflineOnly: skipping dependency downloads. Analysis, export, dry-run and tests still work.'
    }
    if (-not (Test-Path -LiteralPath '.env')) {
        Copy-Item -LiteralPath '.env.example' -Destination '.env'
    }
    New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'inputs\expl') | Out-Null
    Invoke-Checked -Exe $venvPython -Arguments @('project.py', 'test')
    Invoke-Checked -Exe $venvPython -Arguments @('project.py', 'doctor')
    Write-Host ''
    Write-Host 'Setup complete. Double-click Start.cmd for the menu.' -ForegroundColor Green
    Write-Host 'Copy your study CSV files into inputs\expl. No live API requests have been made.'
    exit 0
} catch {
    Write-Host "SETUP ERROR: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host 'If this folder was copied with an old .venv, rerun Setup.ps1 -RecreateVenv.'
    exit 1
}
