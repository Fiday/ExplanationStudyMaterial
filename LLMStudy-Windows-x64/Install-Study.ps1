#Requires -Version 5.1
#Requires -RunAsAdministrator
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$python = Join-Path $root 'python\python.exe'
$entry = Join-Path $root 'study.py'
$stateDir = Join-Path $root 'state'
$taskName = 'LLMPairwiseStudy'

if ($root.TrimEnd('\') -eq [IO.Path]::GetPathRoot($root).TrimEnd('\') -or $root.StartsWith('\\')) {
    throw 'Extract the release into its own folder on a local drive, for example C:\Services\LLMStudy.'
}
if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    throw 'The bundled runtime is missing. Extract the complete ZIP before running setup.'
}
$existing = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
if ($existing -and ($existing.Actions.Count -ne 1 -or $existing.Actions[0].Execute -ne $python)) {
    throw "The task $taskName belongs to a different installation. No task was changed."
}
& $python -B $entry init
if ($LASTEXITCODE -ne 0) { throw 'Configuration failed. See the preceding message.' }
$portOutput = & $python -B $entry port
if ($LASTEXITCODE -ne 0) { throw 'Could not read STUDY_PORT from state\study.env.' }
$port = [int]$portOutput
$url = "http://127.0.0.1:$port"

function Test-StudyHealth {
    try {
        $reply = Invoke-RestMethod -Uri "$url/healthz" -TimeoutSec 2
        return ($reply.status -eq 'ok' -and $reply.app_version -eq '1.4.0' -and $reply.pairs -gt 0)
    } catch { return $false }
}

if ($existing -and $existing.State -eq 'Running') {
    if (Test-StudyHealth) {
        Write-Host "$taskName is already running at $url/"
        return
    }
    throw "The existing task is running but does not answer at $url. Check state\server.log before restarting it."
}

$listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
if ($listeners | Where-Object { $_.Port -eq $port -and $_.Address.ToString() -in @('127.0.0.1', '0.0.0.0', '::') }) {
    throw "Port $port is in use. Stop the foreground study with Ctrl+C, or choose another STUDY_PORT in state\study.env."
}

# Give the built-in Local Service account read access to code and write access to study state.
& icacls.exe $root /grant '*S-1-5-19:(OI)(CI)(RX)' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not grant Local Service read access to the application folder.' }
& icacls.exe $stateDir /grant '*S-1-5-19:(OI)(CI)(M)' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not grant Local Service access to the private state folder.' }

$identity = ([System.Security.Principal.SecurityIdentifier]'S-1-5-19').Translate([System.Security.Principal.NTAccount]).Value
$principal = New-ScheduledTaskPrincipal -UserId $identity -LogonType ServiceAccount -RunLevel Limited
$action = New-ScheduledTaskAction -Execute $python -Argument ('-B -u "{0}" serve --scheduled' -f $entry) -WorkingDirectory $root
$trigger = New-ScheduledTaskTrigger -AtStartup
$taskSettings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 5 -RestartInterval (New-TimeSpan -Minutes 1) -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $taskName -TaskPath '\' -Principal $principal -Action $action -Trigger $trigger -Settings $taskSettings -Force | Out-Null
Start-ScheduledTask -TaskName $taskName -TaskPath '\'

for ($attempt = 0; $attempt -lt 30; $attempt++) {
    Start-Sleep -Seconds 1
    if ((Test-StudyHealth) -and (Get-ScheduledTask -TaskName $taskName -TaskPath '\').State -eq 'Running') {
        Write-Host "Study is ready at $url/ and will start at boot."
        Write-Host "Administrator page: $url/admin"
        Write-Host "Credentials: $stateDir\study.env"
        return
    }
}
throw "The startup task was registered but did not become healthy. Check $stateDir\server.log and Get-ScheduledTaskInfo $taskName."
