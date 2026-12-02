<#
    Deletes this PC's station data: "Also delete all gym data" in the Station setup's uninstall dialog, or /WIPEDATA
    (owner 2026-12-02). Run by the TitanFit Station uninstaller (Windows PowerShell 5.1, elevated) before it removes
    the apps; never by a plain uninstall.

      Deleted: %ProgramData%\TitanFit\local: the encrypted Reception / Cafeteria databases (this PC's copy of the gym
               data, its offline logins and the outbox of changes not sent to the server yet) and their DPAPI key;
               the Station setup's log (logs\vc_redist-x64.log).
      Kept:    station.json (server address, camera, printer, language, theme), so a new Station setup needs no
               typing; and everything of the Server setup on a PC that has both (database, photos, keys, server
               settings, its logs, backups). The server's own data is never touched: after a new Station setup the PC
               loads everything from the server again.
    The Reception and Cafeteria apps running on this PC are closed first: their database is deleted.

    Exit code 0 = deleted (or there was nothing to delete), 3 = something could not be deleted (listed). The lines go
    to the output, which the uninstaller copies into its log.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$DataRoot = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'TitanFit'
$LocalDir = Join-Path $DataRoot 'local'
$LogDir = Join-Path $DataRoot 'logs'
$StationLogs = @('vc_redist-x64.log')
$Apps = @('Gym.Reception.exe', 'Gym.Cafeteria.exe')

function Write-Line([string]$Message) {
    Write-Host ('{0:yyyy-MM-dd HH:mm:ss} {1}' -f (Get-Date), $Message)
}

# Deletes a file or folder; a few tries, since an app that just ended can still hold its database for a moment.
function Remove-PathWithRetry([string]$Path) {
    $problem = ''
    for ($try = 1; $try -le 10; $try++) {
        if (-not (Test-Path -LiteralPath $Path)) { return $true }
        try {
            Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
        } catch {
            $problem = $_.Exception.Message
        }
        if (-not (Test-Path -LiteralPath $Path)) { return $true }
        Start-Sleep -Seconds 1
    }
    Write-Line "  could not delete ${Path}: $problem"
    return $false
}

try {
    Write-Line "=== Wipe: deleting this station's gym data in $DataRoot (station.json is kept) ==="

    $running = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $Apps -contains $_.Name })
    foreach ($process in $running) {
        Write-Line "Closing $($process.Name) (process $($process.ProcessId)): its database is deleted."
        Invoke-CimMethod -InputObject $process -MethodName Terminate -ErrorAction SilentlyContinue | Out-Null
    }
    $deadline = (Get-Date).AddSeconds(20)
    while ((@(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $Apps -contains $_.Name }).Count -gt 0) -and
        (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }

    $deleted = @()
    $notDeleted = @()
    if (Test-Path -LiteralPath $LocalDir) {
        $files = @(Get-ChildItem -LiteralPath $LocalDir -Force -ErrorAction SilentlyContinue | ForEach-Object Name)
        Write-Line ("Deleting $LocalDir (" + $(if ($files) { $files -join ', ' } else { 'empty' }) + ')')
        if (Remove-PathWithRetry $LocalDir) { $deleted += 'local' } else { $notDeleted += 'local' }
    } else {
        Write-Line "No $LocalDir on this PC."
    }
    foreach ($name in $StationLogs) {
        $path = Join-Path $LogDir $name
        if (-not (Test-Path -LiteralPath $path)) { continue }
        if (Remove-PathWithRetry $path) { $deleted += "logs\$name" } else { $notDeleted += "logs\$name" }
    }
    if ((Test-Path -LiteralPath $LogDir) -and -not (Get-ChildItem -LiteralPath $LogDir -Force | Select-Object -First 1)) {
        Remove-Item -LiteralPath $LogDir -Force -ErrorAction SilentlyContinue
    }

    $kept = @(Get-ChildItem -LiteralPath $DataRoot -Force -ErrorAction SilentlyContinue | ForEach-Object Name)
    Write-Line ('Wipe: deleted ' + $(if ($deleted) { $deleted -join ', ' } else { 'nothing' }) + '.')
    Write-Line ('Wipe: left in the data folder: ' + $(if ($kept) { $kept -join ', ' } else { 'nothing' }) + '.')
    if ($notDeleted) {
        Write-Line ('ERROR: wipe incomplete, not deleted: ' + ($notDeleted -join ', '))
        exit 3
    }
    Write-Line 'Wipe: done. After a new Station setup this PC loads everything from the server again.'
    exit 0
} catch {
    Write-Line "ERROR: $($_.Exception.Message)"
    exit 3
}
