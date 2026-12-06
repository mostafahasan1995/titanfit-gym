<#
    Watchdog for the install smoke test in CI, started next to it by the workflow step:

      Start-Process pwsh -WindowStyle Hidden -ArgumentList '-NoProfile', '-File', 'installer/tests/smoke-watchdog.ps1',
          '-WatchPid', $PID, '-LogDir', 'artifacts/install-logs', '-Minutes', 18

    Every 30 s a line in heartbeat.txt: the smoke test's last step and check (progress.txt), the free memory, the busiest
    processes and the TitanFit services. When the smoke test runs longer than -Minutes (or the memory runs out), it writes
    hang-diagnostics.txt (every process the smoke test started with its command line, services, listening ports, the
    server's, the restore's and PostgreSQL's logs, the database's sessions, recent events), then stops the processes the
    smoke test is waiting for and, if it still runs 90 s later, the smoke test itself. So a hang ends the step with its
    logs, well before the job timeout. Ends by itself when the watched process ends.
#>
param(
    [Parameter(Mandatory = $true)][int]$WatchPid,
    [Parameter(Mandatory = $true)][string]$LogDir,
    [int]$Minutes = 18
)

$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$heartbeat = Join-Path $LogDir 'heartbeat.txt'
$diagnostics = Join-Path $LogDir 'hang-diagnostics.txt'
$progress = Join-Path $LogDir 'progress.txt'
$dataRoot = Join-Path $env:ProgramData 'TitanFit'
$started = Get-Date

function Write-Line([string]$Path, [string]$Text) { Add-Content -LiteralPath $Path -Value $Text -Encoding utf8 }

function Get-Tree {
    $all = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)
    $ids = [System.Collections.Generic.HashSet[int]]::new()
    [void]$ids.Add($WatchPid)
    do {
        $added = $false
        foreach ($p in $all) {
            if ($p.ProcessId -ne $PID -and $p.Name -ne 'conhost.exe' -and $ids.Contains([int]$p.ParentProcessId) -and $ids.Add([int]$p.ProcessId)) { $added = $true }
        }
    } while ($added)
    @($all | Where-Object { $_.ProcessId -ne $WatchPid -and $ids.Contains([int]$_.ProcessId) })
}

function Get-LastLine([string]$Path) {
    if (Test-Path -LiteralPath $Path) { (Get-Content -LiteralPath $Path -Tail 1 -ErrorAction SilentlyContinue) } else { '-' }
}

function Write-Heartbeat {
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
    $freeMb = [int]($os.FreePhysicalMemory / 1KB)
    $top = Get-Process -ErrorAction SilentlyContinue | Sort-Object WorkingSet64 -Descending | Select-Object -First 5 |
        ForEach-Object { '{0}({1}) {2:N0}MB {3:N0}s' -f $_.ProcessName, $_.Id, ($_.WorkingSet64 / 1MB), $_.CPU }
    $services = Get-Service TitanFit* -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name)=$($_.Status)" }
    $tree = Get-Tree | ForEach-Object { "$($_.Name)($($_.ProcessId))" }
    Write-Line $heartbeat ('{0:HH:mm:ss} +{1:mm\:ss} free {2} MB | last: {3} | waiting on: {4} | services: {5} | top: {6}' -f
        (Get-Date), ((Get-Date) - $started), $freeMb, (Get-LastLine $progress), ($tree -join ', '), ($services -join ', '), ($top -join ', '))
    $freeMb
}

function Write-Section([string]$Title) { Write-Line $diagnostics "`n===== $Title" }

function Write-FileTail([string]$Path, [int]$Lines = 80) {
    Write-Section "$Path (last $Lines lines)"
    Get-Content -LiteralPath $Path -Tail $Lines -ErrorAction SilentlyContinue | ForEach-Object { Write-Line $diagnostics $_ }
}

function Write-Diagnostics([string]$Reason) {
    Write-Line $diagnostics ('{0:u} {1}' -f (Get-Date), $Reason)
    Write-Section 'Last smoke test lines (progress.txt)'
    Get-Content -LiteralPath $progress -Tail 15 -ErrorAction SilentlyContinue | ForEach-Object { Write-Line $diagnostics $_ }
    Write-Section 'Processes the smoke test started (still running)'
    Get-Tree | ForEach-Object {
        Write-Line $diagnostics ('{0} pid {1} parent {2} started {3:HH:mm:ss}: {4}' -f $_.Name, $_.ProcessId, $_.ParentProcessId, $_.CreationDate, $_.CommandLine)
    }
    Write-Section 'All processes by CPU time'
    Get-Process -ErrorAction SilentlyContinue | Sort-Object CPU -Descending | Select-Object -First 25 | ForEach-Object {
        Write-Line $diagnostics ('{0}({1}) cpu {2:N1}s ws {3:N0}MB threads {4} started {5:HH:mm:ss}' -f $_.ProcessName, $_.Id, $_.CPU, ($_.WorkingSet64 / 1MB), $_.Threads.Count, $_.StartTime)
    }
    Write-Section 'TitanFit and PostgreSQL processes'
    Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^(Gym\.|postgres|pg_|psql|unins|_unins|TitanFit|is-.*\.tmp|setup)' } | ForEach-Object {
        Write-Line $diagnostics ('{0} pid {1} parent {2}: {3}' -f $_.Name, $_.ProcessId, $_.ParentProcessId, $_.CommandLine)
    }
    Write-Section 'Services'
    Get-CimInstance Win32_Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'TitanFit*' -or $_.Name -like 'postgres*' } | ForEach-Object {
        Write-Line $diagnostics ('{0} {1} {2} pid {3} {4}' -f $_.Name, $_.State, $_.StartMode, $_.ProcessId, $_.PathName)
    }
    Write-Section 'Listening TCP ports 5080 and 5433, UDP 5081'
    Get-NetTCPConnection -LocalPort 5080, 5433 -ErrorAction SilentlyContinue | ForEach-Object {
        Write-Line $diagnostics ('tcp {0}:{1} -> {2}:{3} {4} pid {5}' -f $_.LocalAddress, $_.LocalPort, $_.RemoteAddress, $_.RemotePort, $_.State, $_.OwningProcess)
    }
    Get-NetUDPEndpoint -LocalPort 5081 -ErrorAction SilentlyContinue | ForEach-Object { Write-Line $diagnostics ('udp {0}:{1} pid {2}' -f $_.LocalAddress, $_.LocalPort, $_.OwningProcess) }
    Write-Section 'Database sessions (pg_stat_activity)'
    try {
        $admin = [IO.File]::ReadAllText((Join-Path $dataRoot 'database-admin.json')) | ConvertFrom-Json
        $env:PGPASSWORD = $admin.password
        $psql = Join-Path $env:ProgramFiles 'TitanFit\pgsql\bin\psql.exe'
        & $psql -h localhost -p $admin.port -U $admin.username -d postgres -X -A -c "SELECT pid, datname, usename, application_name, state, wait_event_type, wait_event, now() - query_start AS running, left(query, 300) FROM pg_stat_activity WHERE backend_type = 'client backend'" 2>&1 |
            ForEach-Object { Write-Line $diagnostics "$_" }
        & $psql -h localhost -p $admin.port -U $admin.username -d postgres -X -A -c "SELECT l.pid, l.locktype, l.mode, l.granted, l.relation::regclass FROM pg_locks l WHERE NOT l.granted" 2>&1 |
            ForEach-Object { Write-Line $diagnostics "$_" }
    } catch {
        Write-Line $diagnostics "(no database sessions: $($_.Exception.Message))"
    } finally {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    foreach ($log in @(Get-ChildItem (Join-Path $dataRoot 'logs') -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime)) { Write-FileTail $log.FullName }
    $pgLog = Get-ChildItem (Join-Path $dataRoot 'pgdata\log') -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($pgLog) { Write-FileTail $pgLog.FullName 120 }
    Write-Section 'Application and System events (last 30 minutes)'
    foreach ($logName in 'Application', 'System') {
        Get-WinEvent -FilterHashtable @{ LogName = $logName; StartTime = (Get-Date).AddMinutes(-30) } -ErrorAction SilentlyContinue |
            Where-Object { $_.LevelDisplayName -ne 'Information' -or $_.ProviderName -match 'PostgreSQL|TitanFit|Gym\.Api|Service Control Manager|MsiInstaller|RestartManager' } |
            Select-Object -First 60 |
            ForEach-Object { Write-Line $diagnostics ('{0:HH:mm:ss} {1} {2} {3}: {4}' -f $_.TimeCreated, $logName, $_.LevelDisplayName, $_.ProviderName, ($_.Message -replace '\s+', ' ')) }
    }
}

$deadline = $started.AddMinutes($Minutes)
$next = Get-Date
while (Get-Process -Id $WatchPid -ErrorAction SilentlyContinue) {
    if ((Get-Date) -ge $next) {
        $freeMb = Write-Heartbeat
        $next = (Get-Date).AddSeconds(30)
        $reason = if ((Get-Date) -ge $deadline) { "The install smoke test still runs after $Minutes minutes." }
            elseif ($freeMb -gt 0 -and $freeMb -lt 700) { "Free memory is down to $freeMb MB." }
        if ($reason) {
            Write-Diagnostics $reason
            $tree = @(Get-Tree)
            Write-Line $heartbeat "$reason Stopping what the smoke test waits for: $(($tree | ForEach-Object { "$($_.Name)($($_.ProcessId))" }) -join ', ')"
            # Deepest first: the setups and scripts the smoke test waits for; the smoke test then fails and collects its logs.
            [array]::Reverse($tree)
            foreach ($p in $tree) { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue }
            $end = (Get-Date).AddSeconds(90)
            while ((Get-Process -Id $WatchPid -ErrorAction SilentlyContinue) -and (Get-Date) -lt $end) { Start-Sleep -Seconds 2 }
            if (Get-Process -Id $WatchPid -ErrorAction SilentlyContinue) {
                Write-Line $heartbeat 'The smoke test still runs: stopping it.'
                Stop-Process -Id $WatchPid -Force -ErrorAction SilentlyContinue
            }
            break
        }
    }
    Start-Sleep -Seconds 2
}
