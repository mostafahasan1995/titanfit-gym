<#
    Run by the TitanFit setups before they replace the program files, and by their uninstallers before they remove them
    (Windows PowerShell 5.1, elevated; its lines go into the setup log): closes the TitanFit apps that run from these
    files (every instance, also the Admin app's kiosk and rate reminder, in any user's session), then waits until each
    file can be replaced.

      -AppDir  the install folder (C:\Program Files\TitanFit)
      -Files   the program files the setup replaces, relative to -AppDir, comma-separated
               (e.g. "Reception\Gym.Reception.exe,Cafeteria\Gym.Cafeteria.exe")

    Only our own apps are closed, by their exact path. The setups do not let Windows Restart Manager close programs
    (CloseApplications=no): it closes every program that has one of the files open at that moment, also one that only
    reads it, e.g. an antivirus scanning a program that just ran, or a backup or management agent. In CI it closed the
    runner's own agent and the job's machine was lost (docs/PLAN.md "Installers"). Such a reader only holds the file for
    a moment: this waits for it (up to 60 s) instead of closing it.

    Exit code 0 = the files can be replaced; 1 = a file is still in use after 60 s (named; the setup then reports the
    file it cannot replace).
#>
param(
    [Parameter(Mandatory = $true)][string]$AppDir,
    [Parameter(Mandatory = $true)][string]$Files
)

$ErrorActionPreference = 'Stop'

function Write-Line([string]$Message) {
    Write-Host ('{0:yyyy-MM-dd HH:mm:ss} close-apps: {1}' -f (Get-Date), $Message)
}

# True when the file can be opened with no sharing: nothing else has it open.
function Test-FileFree([string]$Path) {
    try {
        $stream = [System.IO.File]::Open($Path, 'Open', 'ReadWrite', 'None')
        $stream.Dispose()
        return $true
    } catch {
        return $false
    }
}

$paths = @($Files.Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ } | ForEach-Object { Join-Path $AppDir $_ } |
    Where-Object { Test-Path -LiteralPath $_ })
if ($paths.Count -eq 0) {
    Write-Line 'nothing installed yet.'
    exit 0
}

$running = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.ExecutablePath -and ($paths -contains $_.ExecutablePath) })
foreach ($process in $running) {
    Write-Line "closing $($process.ExecutablePath) (process $($process.ProcessId), $($process.CommandLine))"
    Invoke-CimMethod -InputObject $process -MethodName Terminate -ErrorAction SilentlyContinue | Out-Null
}
$deadline = (Get-Date).AddSeconds(20)
while ((Get-Date) -lt $deadline -and @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
            Where-Object { $_.ExecutablePath -and ($paths -contains $_.ExecutablePath) }).Count -gt 0) {
    Start-Sleep -Milliseconds 250
}

$started = Get-Date
$deadline = $started.AddSeconds(60)
$busy = @($paths | Where-Object { -not (Test-FileFree $_) })
if ($busy.Count -gt 0) {
    Write-Line "in use by another program (e.g. an antivirus scan), waiting: $($busy -join ', ')"
}
while ($busy.Count -gt 0 -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $busy = @($busy | Where-Object { -not (Test-FileFree $_) })
}
if ($busy.Count -gt 0) {
    Write-Line "still in use after 60 s: $($busy -join ', ')"
    exit 1
}
Write-Line ('ready to replace {0} file(s); closed {1} app(s); waited {2:N1} s for other programs.' -f $paths.Count, $running.Count, ((Get-Date) - $started).TotalSeconds)
exit 0
