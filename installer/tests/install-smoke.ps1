<#
    Install smoke test for the TitanFit setups on a clean Windows runner (pwsh, elevated). From the repo root:

      ./installer/tests/install-smoke.ps1 -InstallersDir artifacts/installers -LogDir artifacts/install-logs

    1. Server setup, silent: both services run, the database listens on localhost:5433 only, /health is ok,
       server.json is readable only by SYSTEM and Administrators, firewall rules (TCP 5080, UDP 5081), the server id and
       the LAN discovery answer (H2: loopback and the LAN address), first admin, login, pg_dump,
       "Back up now" through the API (file in the protected backups folder, H2: with its fingerprint key copy; the key
       export and import) and restore-backup.ps1 (H2: it hands the key copy to the server); the installed
       Admin app's --self-test (SkiaSharp, HarfBuzz, the dashboard chart, v0.8: OpenCV for the staff photo); the exchange rate reminder: its logon start
       (HKLM Run), the rate status without a login from this PC, "Keep same rate", and Gym.Admin.exe --rate-reminder --check;
       the staff attendance kiosk's Start menu shortcut "TitanFit Attendance" and Gym.Admin.exe --attendance-kiosk --check
       (its local-only endpoints answer this PC without a login).
    2. Server setup again (upgrade): config, data and login are kept.
    3. Station setup, silent: a bad /SERVERURL is refused; a good one writes station.json; apps and shortcuts; the
       Visual C++ runtime step in its log (ran with exit code 0 / 1638 / 3010, or skipped because the installed
       runtime is at least the bundled one) and the runtime registered; the installed Reception (OpenCV, ZXing,
       QRCoder, sounds; v0.8 part 4: SkiaSharp, HarfBuzz and the chart of the Management pages) and Cafeteria
       (receipt drawing, XPS print document) apps' --self-test. Then the Station setup
       again over it (upgrade) with the Cafeteria app running: the setup closes it (close-apps.ps1, only our own apps).
    Our running apps are closed by the setups and uninstallers themselves (close-apps.ps1): the Server upgrade with the
       attendance kiosk and the rate reminder running, the Station upgrade with the Cafeteria app, the Station uninstall
       with the Cafeteria app (the server's Admin app keeps running), the Server uninstall with the kiosk.
    No setup uses Windows Restart Manager (CloseApplications=no): it closed every program that had one of the files open,
       in CI the runner's own agent right after a self-test, and the job was lost (docs/PLAN.md "Installers").
    station.json (steps 1, 2, 3, 6, 9, 11): the users signed in at the PC (Interactive) may modify it (an entry on the
       file only, owner Administrators), no station.json.tmp is left and %ProgramData%\TitanFit keeps its permissions.
       Before the Server upgrade and the Station upgrade the file is set back to how v0.5.0 left it (no Interactive
       entry, a leftover station.json.tmp): the upgrades fix it. A temporary standard (non-admin) local user, signed in
       interactively, saves station.json in place like the apps (after the fresh Server setup and both upgrades), could
       not before the Server upgrade (the v0.5.0 bug), and still cannot read server.json; the user is deleted at the end.
    4. Uninstall both, each with one of its apps running (closed by the uninstaller): services, firewall rule, the
       reminder's logon start and program files are gone; %ProgramData%\TitanFit is kept.
    5. Server setup once more (server only): the kept database is used again (same admin login works); no reminder start.
    6. Station setup again, in Arabic, on the kept station data.
    7. The Server uninstall dialog (English, driven through Win32 messages, screenshots in uninstall-dialog\): "Also
       delete all gym data" is unchecked; ticked, Uninstall shows the one warning; No goes back; Cancel removes nothing.
    8. Server uninstall with /WIPEDATA (silent): services gone; pgdata, photos, keys, server.json, database-admin.json,
       the backup settings and state and the server's logs deleted; the backups folder, a backup folder chosen outside
       the data folder, station.json and the station's local\ kept.
    9. Server setup after the wipe: a first install (new cluster, first admin needed again, the old login refused, a new
       database epoch for the stations, default backup settings); the pre-wipe backup restores (the old login works).
   10. The Station uninstall dialog in Arabic: tick, Uninstall, the warning, Yes: the uninstaller runs again silently
       with /WIPEDATA and shows the result; local\ deleted, station.json kept, the server untouched.
   11. The Station uninstall dialog in English, unticked: Uninstall (no warning) runs the plain uninstall; the data kept.
    Never prints a password.
#>
param(
    [Parameter(Mandatory = $true)][string]$InstallersDir,
    [Parameter(Mandatory = $true)][string]$LogDir
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$PSNativeCommandUseErrorActionPreference = $false

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$LogDir = (Resolve-Path $LogDir).Path
$serverSetup = (Get-ChildItem $InstallersDir -Filter 'TitanFit-Server-Setup-*.exe' | Select-Object -First 1).FullName
$stationSetup = (Get-ChildItem $InstallersDir -Filter 'TitanFit-Station-Setup-*.exe' | Select-Object -First 1).FullName
if (-not $serverSetup -or -not $stationSetup) { throw "Setups not found in $InstallersDir" }

$api = 'http://localhost:5080'
$appDir = Join-Path $env:ProgramFiles 'TitanFit'
$dataRoot = Join-Path $env:ProgramData 'TitanFit'
$serverJson = Join-Path $dataRoot 'server.json'
$stationJson = Join-Path $dataRoot 'station.json'
$startMenu = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\TitanFit'
$desktop = Join-Path $env:PUBLIC 'Desktop'
$pgBin = Join-Path $appDir 'pgsql\bin'
$adminUser = 'smoke.admin'
$adminPassword = 'Smoke-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
$adminName = [regex]::Unescape('مدير النادي Smoke')   # Arabic + Latin
$serverAppId = '{F9725C28-3C15-4C8C-99BA-B5D5F7DE8F2C}_is1'
$stationAppId = '{5891D355-E549-4044-8A8D-82BD75ADCEEA}_is1'
$runKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
$standardUser = 'titanfit-smoke'
$standardPassword = 'Tf9!' + [guid]::NewGuid().ToString('N').Substring(0, 10)   # 14 characters: net user asks nothing
$script:checks = 0
$script:started = Get-Date
$progressFile = Join-Path $LogDir 'progress.txt'   # the last step and check, for the CI watchdog (smoke-watchdog.ps1)

function Get-Stamp { '{0:HH:mm:ss} +{1:mm\:ss}' -f (Get-Date), ((Get-Date) - $script:started) }

function Add-ProgressLine([string]$Text) { Add-Content -LiteralPath $progressFile -Value "$(Get-Stamp) $Text" -Encoding utf8 }

function Write-Step([string]$Text) {
    Write-Host "`n=== [$(Get-Stamp)] $Text"
    Add-ProgressLine "=== $Text"
}

function Assert-True([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    $script:checks++
    Write-Host "  ok  $Message"
    Add-ProgressLine "ok $Message"
}

function Invoke-Setup([string]$Exe, [string]$LogName, [string[]]$Arguments = @()) {
    $log = Join-Path $LogDir $LogName
    $all = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Arguments
    Write-Host "  > [$(Get-Stamp)] $(Split-Path -Leaf $Exe) $($all -join ' ')"
    Add-ProgressLine "> $(Split-Path -Leaf $Exe) $($all -join ' ')"
    $started = Get-Date
    $process = Start-Process -FilePath $Exe -ArgumentList $all -Wait -PassThru
    Write-Host ("    exit code {0} after {1:N0} s" -f $process.ExitCode, ((Get-Date) - $started).TotalSeconds)
    return $process.ExitCode
}

function Invoke-Uninstall([string]$AppId, [string]$LogName, [string[]]$Arguments = @()) {
    $key = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
    $uninstaller = (Get-ItemProperty $key).UninstallString.Trim('"')
    $code = Invoke-Setup $uninstaller $LogName $Arguments
    $deadline = (Get-Date).AddMinutes(3)
    while ((Test-Path $key) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }   # the uninstaller runs a temp copy
    Assert-True ($code -eq 0) "uninstaller exit code 0 ($LogName)"
    Assert-True (-not (Test-Path $key)) "uninstall entry removed ($AppId)"
}

function Get-Json([string]$Path, [string]$Token) {
    $headers = @{}
    if ($Token) { $headers.Authorization = "Bearer $Token" }
    Invoke-RestMethod -Uri "$api$Path" -Headers $headers -TimeoutSec 20
}

function Send-Json([string]$Path, $Body, [string]$Token, [string]$Method = 'Post') {
    $status = 0
    $headers = @{}
    if ($Token) { $headers.Authorization = "Bearer $Token" }
    $json = $Body | ConvertTo-Json -Compress
    $response = Invoke-RestMethod -Method $Method -Uri "$api$Path" -Headers $headers -ContentType 'application/json; charset=utf-8' -Body $json `
        -SkipHttpErrorCheck -StatusCodeVariable status -TimeoutSec 120
    [pscustomobject]@{ Status = [int]$status; Body = $response }
}

function Get-Sids([string]$Path) {
    @((Get-Acl $Path).Access | ForEach-Object { $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value } | Sort-Object -Unique)
}

# station.json as the setups leave it: the users signed in at the PC (Interactive, S-1-5-4) may modify it, the file's only
# own entry (the inherited ones stay), owner Administrators; no leftover station.json.tmp; the data folder unchanged.
function Assert-StationJsonAcl([string]$When) {
    $acl = Get-Acl $stationJson
    $own = @($acl.Access | Where-Object { -not $_.IsInherited })
    $modify = [Security.AccessControl.FileSystemRights]::Modify
    $interactive = @($own | Where-Object {
            $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value -eq 'S-1-5-4' -and
            $_.AccessControlType -eq 'Allow' -and ($_.FileSystemRights -band $modify) -eq $modify })
    Assert-True ($own.Count -eq 1 -and $interactive.Count -eq 1) "station.json: Interactive (S-1-5-4) may modify it, its only own entry ($When)"
    $owner = $acl.GetOwner([Security.Principal.SecurityIdentifier]).Value
    Assert-True (-not $acl.AreAccessRulesProtected -and $owner -eq 'S-1-5-32-544') "station.json: the inherited entries stay, owner $owner ($When)"
    Assert-True (-not (Test-Path "$stationJson.tmp")) "no station.json.tmp left ($When)"
    Assert-True ((Get-Acl $dataRoot).Sddl -eq $script:dataRootSddl) "%ProgramData%\TitanFit keeps its permissions ($When)"
}

# station.json as a v0.5.0 setup left it: no Interactive entry; and a leftover station.json.tmp (made by an admin).
function Set-OldStationJsonAcl {
    & icacls.exe $stationJson /remove:g '*S-1-5-4' /Q | Out-Null
    Set-Content -LiteralPath "$stationJson.tmp" -Value '{}' -Encoding ascii
    Assert-True ($LASTEXITCODE -eq 0 -and (Get-Sids $stationJson) -notcontains 'S-1-5-4' -and (Test-Path "$stationJson.tmp")) 'station.json set back to v0.5.0: no Interactive entry, a leftover station.json.tmp'
}

# A standard (non-admin) local user, signed in as a person at this PC is (LOGON32_LOGON_INTERACTIVE), made once for this
# test and deleted at the end. Its token, or $null when the runner does not allow it (the checks are then skipped).
function Get-StandardUserToken {
    if ($script:standardToken -or $script:standardSkipped) { return $script:standardToken }
    try {
        $out = & net.exe user $standardUser $standardPassword /add /comment:'TitanFit install smoke test' 2>&1
        if ($LASTEXITCODE -ne 0) { throw "net user /add: exit code $LASTEXITCODE $out" }
        $script:standardUserMade = $true
        $script:standardToken = [StandardUser]::Logon($standardUser, $standardPassword)
    } catch {
        $script:standardSkipped = $_.Exception.Message
        Write-Host "::warning::The standard user checks are skipped: $($script:standardSkipped)"
        return $null
    }
    $groups = [StandardUser]::Groups($script:standardToken)
    Assert-True ($groups -contains 'S-1-5-4' -and $groups -contains 'S-1-5-32-545' -and $groups -notcontains 'S-1-5-32-544') "a temporary standard user $standardUser signed in: Interactive and Users, not Administrators"
    $script:standardToken
}

# As the standard user: saves station.json in place, as the apps do (StationSettingsStore.Save); the file keeps its
# permissions. server.json stays unreadable for that user.
function Assert-StandardUserSaves([string]$When) {
    $token = Get-StandardUserToken
    if (-not $token) { return }
    $settings = Get-Content -Raw $stationJson | ConvertFrom-Json
    $settings | Add-Member -NotePropertyName 'lastUsername' -NotePropertyValue 'smoke.standard.user' -Force
    $content = $settings | ConvertTo-Json
    $sddl = (Get-Acl $stationJson).Sddl
    $result = [StandardUser]::WriteInPlace($token, $stationJson, $content)
    Assert-True ($result -eq 'ok' -and [IO.File]::ReadAllText($stationJson) -ceq $content) "the standard user saves station.json in place ($When): $result"
    Assert-True ((Get-Acl $stationJson).Sddl -eq $sddl) "station.json keeps its permissions after that save ($When)"
    $read = [StandardUser]::Read($token, $serverJson)
    Assert-True ($read -like 'UnauthorizedAccessException*') "the standard user still cannot read server.json ($When)"
}

# As the standard user on a v0.5.0 station.json: writing it is denied (the bug), the file unchanged.
function Assert-StandardUserCannotSave([string]$When) {
    $token = Get-StandardUserToken
    if (-not $token) { return }
    $hash = (Get-FileHash $stationJson).Hash
    $result = [StandardUser]::WriteInPlace($token, $stationJson, '{}')
    Assert-True ($result -like 'UnauthorizedAccessException*' -and (Get-FileHash $stationJson).Hash -eq $hash) "the standard user cannot save station.json ($When): $result"
}

function Get-AppConnection {
    $settings = Get-Content -Raw $serverJson | ConvertFrom-Json
    $parts = @{}
    foreach ($pair in $settings.ConnectionStrings.Gym.Split(';')) {
        $kv = $pair.Split('=', 2)
        if ($kv.Count -eq 2) { $parts[$kv[0].Trim()] = $kv[1] }
    }
    $parts
}

function Invoke-Pg([string]$Tool, [string[]]$Arguments) {
    Add-ProgressLine "> $Tool $($Arguments -join ' ')"
    $connection = Get-AppConnection
    $env:PGPASSWORD = $connection.Password
    try {
        $output = & (Join-Path $pgBin "$Tool.exe") -h localhost -p $connection.Port -U $connection.Username @Arguments 2>&1
        $code = $LASTEXITCODE
    } finally {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    if ($code -ne 0) { throw "$Tool failed ($code): $output" }
    $output
}

function Assert-ServerRunning([string]$When) {
    foreach ($name in 'TitanFitDatabase', 'TitanFitServer') {
        $service = Get-Service -Name $name -ErrorAction SilentlyContinue
        Assert-True ($null -ne $service -and $service.Status -eq 'Running') "service $name is running ($When)"
        Assert-True ($service.StartType -eq 'Automatic') "service $name starts automatically"
    }
    $health = Get-Json '/health'
    Assert-True ($health.status -eq 'ok') "GET /health status ok, version $($health.version) ($When)"
}

# H2: one LAN discovery request by UDP to the server at $Address; the parsed JSON answer, or $null after 3 s.
function Invoke-Discovery([string]$Address) {
    $udp = New-Object System.Net.Sockets.UdpClient(0)
    try {
        $udp.Client.ReceiveTimeout = 3000
        $request = [System.Text.Encoding]::UTF8.GetBytes('TITANFIT-DISCOVER 1')
        [void]$udp.Send($request, $request.Length, $Address, 5081)
        $remote = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
        $data = $udp.Receive([ref]$remote)
        return [System.Text.Encoding]::UTF8.GetString($data) | ConvertFrom-Json
    } catch {
        Write-Host "    discovery via ${Address}: $($_.Exception.Message)"
        return $null
    } finally {
        $udp.Close()
    }
}

# H2: the server answers the LAN discovery (loopback and its own LAN address) with the id in server.json, its version,
# port 5080 and its addresses; /health gives the same id.
function Assert-Discovery([string]$When) {
    $serverId = [string](Get-Content -Raw $serverJson | ConvertFrom-Json).ServerId
    $parsed = [guid]::Empty
    Assert-True ([guid]::TryParse($serverId, [ref]$parsed) -and $parsed -ne [guid]::Empty) "server.json has a ServerId ($serverId, $When)"
    $health = Get-Json '/health'
    Assert-True ([string]$health.serverId -eq $serverId) "GET /health gives the server id ($($health.serverId), $When)"
    $lan = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress)
    foreach ($address in @('127.0.0.1') + @($lan | Select-Object -First 1)) {
        $reply = $null
        for ($try = 1; $try -le 10 -and $null -eq $reply; $try++) {
            $reply = Invoke-Discovery $address
            if ($null -eq $reply) { Start-Sleep -Seconds 2 }
        }
        Assert-True ($null -ne $reply) "UDP 5081 discovery answered via $address ($When)"
        if ($null -eq $reply) { continue }
        Assert-True ([string]$reply.serverId -eq $serverId) "discovery via ${address}: server id $($reply.serverId)"
        Assert-True ($reply.httpPort -eq 5080 -and [string]$reply.version -eq [string]$health.version) "discovery via ${address}: port $($reply.httpPort), version $($reply.version)"
        Assert-True ([string]$reply.machine -eq $env:COMPUTERNAME -and [string]$reply.gymName) "discovery via ${address}: PC $($reply.machine), gym $($reply.gymName)"
        $addresses = @($reply.addresses)
        Assert-True ($addresses.Count -ge 1 -and ($lan.Count -eq 0 -or ($addresses | Where-Object { $lan -contains $_ }))) "discovery via ${address}: LAN addresses $($addresses -join ', ')"
    }
}

function Assert-Login([string]$When) {
    $login = Send-Json '/api/auth/login' @{ username = $adminUser; password = $adminPassword }
    Assert-True ($login.Status -eq 200 -and $login.Body.token) "admin login works ($When)"
    $me = Get-Json '/api/auth/me' $login.Body.token
    Assert-True ($me.fullName -eq $adminName -and $me.role -eq 'Admin') "GET /api/auth/me: Arabic full name and role Admin ($When)"
}

# Runs an installed app with --self-test (no window, camera or printer): exit code 0, every expected check passed.
function Assert-SelfTest([string]$Exe, [string[]]$Expected) {
    Add-ProgressLine "> $Exe --self-test"
    $name = [IO.Path]::GetFileNameWithoutExtension($Exe)
    $out = Join-Path $LogDir "$name-self-test.txt"
    $process = Start-Process -FilePath $Exe -ArgumentList '--self-test' -NoNewWindow -PassThru `
        -RedirectStandardOutput $out -RedirectStandardError "$out.err"
    $null = $process.Handle   # keeps the exit code readable after the process ends
    if (-not $process.WaitForExit(180000)) {
        $process.Kill()
        throw "FAILED: $name --self-test timed out"
    }
    $process.WaitForExit()
    $lines = @(Get-Content $out -ErrorAction SilentlyContinue) + @(Get-Content "$out.err" -ErrorAction SilentlyContinue)
    $lines | ForEach-Object { Write-Host "    | $_" }
    Assert-True ($process.ExitCode -eq 0) "$name --self-test exit code $($process.ExitCode) (installed exe)"
    $all = $Expected.Count + 4   # + embedded fonts, WPF rendering, per-monitor DPI awareness, Visual C++ runtime in use
    Assert-True (@($lines | Where-Object { $_ -match "self-test: all $all checks passed\.$" }).Count -eq 1) "$name self-test: all $all checks passed"
    $missing = @(@('Embedded fonts', 'WPF rendering', 'Per-monitor DPI awareness', 'Visual C++ runtime in use') + $Expected | Where-Object {
        $check = $_
        @($lines | Where-Object { $_.StartsWith("PASS  $check", [StringComparison]::Ordinal) }).Count -ne 1
    })
    Assert-True ($missing.Count -eq 0) "$name self-test PASS lines: $(($Expected) -join ', ') $(if ($missing) { "(missing: $($missing -join ', '))" })"
}

# The logon start of the daily exchange rate reminder (HKLM Run, value TitanFitRateReminder), or null.
function Get-ReminderStart {
    (Get-ItemProperty -Path $runKey -Name 'TitanFitRateReminder' -ErrorAction SilentlyContinue).TitanFitRateReminder
}

# Runs the installed Gym.Admin.exe --rate-reminder --check (no window): exit code 0 and the expected lines.
function Assert-ReminderCheck([string]$When, [string[]]$Expected) {
    $exe = Join-Path $appDir 'Admin\Gym.Admin.exe'
    $out = Join-Path $LogDir "rate-reminder-check-$($When -replace '\W', '-').txt"
    $process = Start-Process -FilePath $exe -ArgumentList '--rate-reminder', '--check' -NoNewWindow -PassThru `
        -RedirectStandardOutput $out -RedirectStandardError "$out.err"
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        throw "FAILED: Gym.Admin.exe --rate-reminder --check timed out ($When)"
    }
    $process.WaitForExit()
    $lines = @(Get-Content $out -ErrorAction SilentlyContinue) + @(Get-Content "$out.err" -ErrorAction SilentlyContinue)
    $lines | ForEach-Object { Write-Host "    | $_" }
    Assert-True ($process.ExitCode -eq 0) "Gym.Admin.exe --rate-reminder --check exit code $($process.ExitCode) ($When)"
    foreach ($text in $Expected) {
        Assert-True (@($lines | Where-Object { $_.Contains($text) }).Count -ge 1) "rate reminder check ($When) says: $text"
    }
    Assert-True (-not (Get-Process -Name 'Gym.Admin' -ErrorAction SilentlyContinue)) "no Gym.Admin process left running ($When)"
}

# Runs the installed Gym.Admin.exe --attendance-kiosk --check (no window): the staff attendance kiosk's local-only
# endpoints answer this PC without a login; exit code 0 and the expected lines.
function Assert-KioskCheck([string[]]$Expected) {
    $exe = Join-Path $appDir 'Admin\Gym.Admin.exe'
    $out = Join-Path $LogDir 'attendance-kiosk-check.txt'
    $process = Start-Process -FilePath $exe -ArgumentList '--attendance-kiosk', '--check' -NoNewWindow -PassThru `
        -RedirectStandardOutput $out -RedirectStandardError "$out.err"
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        throw 'FAILED: Gym.Admin.exe --attendance-kiosk --check timed out'
    }
    $process.WaitForExit()
    $lines = @(Get-Content $out -ErrorAction SilentlyContinue) + @(Get-Content "$out.err" -ErrorAction SilentlyContinue)
    $lines | ForEach-Object { Write-Host "    | $_" }
    Assert-True ($process.ExitCode -eq 0) "Gym.Admin.exe --attendance-kiosk --check exit code $($process.ExitCode)"
    foreach ($text in $Expected) {
        Assert-True (@($lines | Where-Object { $_.Contains($text) }).Count -ge 1) "attendance kiosk check says: $text"
    }
    Assert-True (-not (Get-Process -Name 'Gym.Admin' -ErrorAction SilentlyContinue)) 'no Gym.Admin process left running (attendance kiosk check)'
}

function Assert-ServicesGone {
    $deadline = (Get-Date).AddMinutes(1)
    while ((Get-Service TitanFitServer, TitanFitDatabase -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) { Start-Sleep 1 }
    Assert-True (-not (Get-Service TitanFitServer -ErrorAction SilentlyContinue)) 'service TitanFitServer removed'
    Assert-True (-not (Get-Service TitanFitDatabase -ErrorAction SilentlyContinue)) 'service TitanFitDatabase removed'
}

# --- The uninstall dialog: Win32 helpers -------------------------------------------------------------------------
# Finds the uninstaller's visible windows (unins00N.exe and its temporary copy _unins.tmp), reads their texts, clicks a
# control the way its parent sees a click (WM_COMMAND + BN_CLICKED, posted, so a modal box it opens never blocks the
# test; works for the VCL dialogs and the Windows message box) and captures a window (PrintWindow).
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class UninstallUi
{
    private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);

    public static IntPtr[] Windows(int[] processIds)
    {
        var ids = new HashSet<uint>();
        foreach (var id in processIds) ids.Add((uint)id);
        var found = new List<IntPtr>();
        EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid); if (ids.Contains(pid) && IsWindowVisible(h)) found.Add(h); return true; }, IntPtr.Zero);
        return found.ToArray();
    }

    public static IntPtr[] Children(IntPtr parent)
    {
        var found = new List<IntPtr>();
        EnumChildWindows(parent, (h, l) => { found.Add(h); return true; }, IntPtr.Zero);
        return found.ToArray();
    }

    public static string ClassOf(IntPtr hWnd)
    {
        var name = new StringBuilder(256);
        GetClassNameW(hWnd, name, name.Capacity);
        return name.ToString();
    }

    public static string TextOf(IntPtr hWnd)
    {
        int length = (int)SendMessageW(hWnd, 0x000E, IntPtr.Zero, IntPtr.Zero);   // WM_GETTEXTLENGTH
        var text = new StringBuilder(length + 1);
        SendMessageW(hWnd, 0x000D, (IntPtr)text.Capacity, text);                // WM_GETTEXT
        return text.ToString();
    }

    public static int CheckState(IntPtr hWnd) { return (int)SendMessageW(hWnd, 0x00F0, IntPtr.Zero, IntPtr.Zero); }   // BM_GETCHECK

    public static int ControlId(IntPtr hWnd) { return GetDlgCtrlID(hWnd); }

    public static bool Click(IntPtr control)
    {
        return PostMessageW(GetParent(control), 0x0111, (IntPtr)(GetDlgCtrlID(control) & 0xFFFF), control);   // WM_COMMAND, BN_CLICKED (0)
    }

    public static IntPtr Capture(IntPtr hWnd)
    {
        RECT r;
        GetWindowRect(hWnd, out r);
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr dc = CreateCompatibleDC(screen);
        IntPtr bitmap = CreateCompatibleBitmap(screen, Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
        IntPtr old = SelectObject(dc, bitmap);
        PrintWindow(hWnd, dc, 2);   // PW_RENDERFULLCONTENT
        SelectObject(dc, old);
        DeleteDC(dc);
        ReleaseDC(IntPtr.Zero, screen);
        return bitmap;
    }
}
'@
Add-Type -AssemblyName System.Drawing

# Signs in a local user (interactive logon) and reads or writes a file as that user (impersonation).
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

public static class StandardUser
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LogonUserW(string user, string domain, string password, int logonType, int provider, out SafeAccessTokenHandle token);

    public static SafeAccessTokenHandle Logon(string user, string password)
    {
        SafeAccessTokenHandle token;
        if (!LogonUserW(user, ".", password, 2 /* LOGON32_LOGON_INTERACTIVE */, 0, out token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return token;
    }

    public static string[] Groups(SafeAccessTokenHandle token)
    {
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            return identity.Groups.Select(g => g.Value).ToArray();
    }

    // Like StationSettingsStore.Save on an existing file: open, empty, write, flush. "ok" or the error.
    public static string WriteInPlace(SafeAccessTokenHandle token, string path, string content)
    {
        return WindowsIdentity.RunImpersonated(token, () =>
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(content);
                    stream.SetLength(0);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                return "ok";
            }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; }
        });
    }

    public static string Read(SafeAccessTokenHandle token, string path)
    {
        return WindowsIdentity.RunImpersonated(token, () =>
        {
            try { File.ReadAllBytes(path); return "ok"; }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; }
        });
    }
}
'@

function Get-UninstallerProcessIds {
    @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like '_unins*' -or $_.ProcessName -like 'unins0*' } |
        ForEach-Object { $_.Id })
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds = 30) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
}

# One of our installed apps, started like a user would, for a setup or an uninstaller to close: a window, or the rate
# reminder (no window, it waits in the background).
function Start-OwnApp([string]$Exe, [string[]]$Arguments, [string]$What) {
    $process = if ($Arguments) { Start-Process -FilePath $Exe -ArgumentList $Arguments -PassThru } else { Start-Process -FilePath $Exe -PassThru }
    if ($Arguments -contains '--rate-reminder') {
        Start-Sleep -Seconds 5
    } else {
        Wait-Until { $process.Refresh(); $process.HasExited -or $process.MainWindowHandle -ne [IntPtr]::Zero } 60
    }
    Assert-True (-not $process.HasExited) "$What runs (process $($process.Id))"
    return $process
}

# The close-apps.ps1 lines of a setup or uninstall log; the app's process was closed by it.
function Assert-ClosedByCloseApps($Process, [string]$LogName, [string]$What) {
    $lines = @(Get-Content (Join-Path $LogDir $LogName) | Where-Object { $_ -match 'close-apps: ' })
    $lines | ForEach-Object { Write-Host "    $_" }
    Wait-Until { $Process.HasExited } 10
    Assert-True ($Process.HasExited -and @($lines | Where-Object { $_ -match "close-apps: closing .+ \(process $($Process.Id), " }).Count -eq 1) "$What closed by close-apps.ps1 ($LogName)"
    return $lines
}

# The first visible window of an uninstaller process with one of these classes: TSetupForm (the uninstall dialog),
# #32770 or TTaskDialogForm (a message box: Windows' own, or Inno Setup's when a style is active).
function Wait-UninstallerWindow([string[]]$Classes, [IntPtr[]]$Except = @(), [int]$Seconds = 90) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    do {
        $ids = @(Get-UninstallerProcessIds)
        foreach ($window in [UninstallUi]::Windows([int[]]$ids)) {
            if (($Classes -contains [UninstallUi]::ClassOf($window)) -and -not ($Except -contains $window)) { return $window }
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    $seen = @(foreach ($window in [UninstallUi]::Windows([int[]]@(Get-UninstallerProcessIds))) { "$([UninstallUi]::ClassOf($window)) '$([UninstallUi]::TextOf($window))'" })
    throw "FAILED: no uninstaller window of class $($Classes -join ' / ') within $Seconds s (visible: $($seen -join ', '))"
}

function Get-WindowText([IntPtr]$Window) {
    $texts = @([UninstallUi]::TextOf($Window))
    foreach ($child in [UninstallUi]::Children($Window)) {
        if ([UninstallUi]::IsWindowVisible($child)) { $texts += [UninstallUi]::TextOf($child) }
    }
    ($texts | Where-Object { $_ }) -join "`n"
}

# A visible child control by class and/or caption (without the & of its access key) or control id.
function Find-Control([IntPtr]$Window, [string]$Class, [string[]]$Captions = @(), [int[]]$Ids = @()) {
    foreach ($child in [UninstallUi]::Children($Window)) {
        if (-not [UninstallUi]::IsWindowVisible($child)) { continue }
        if ($Class -and [UninstallUi]::ClassOf($child) -ne $Class) { continue }
        if ($Captions.Count -gt 0 -or $Ids.Count -gt 0) {
            $caption = [UninstallUi]::TextOf($child).Replace('&', '')
            if (-not (($Captions -contains $caption) -or ($Ids -contains [UninstallUi]::ControlId($child)))) { continue }
        }
        return $child
    }
    throw "FAILED: no control '$Class' $($Captions -join ' / ') in the window '$([UninstallUi]::TextOf($Window))'"
}

function Save-WindowImage([IntPtr]$Window, [string]$Name) {
    try {
        $folder = Join-Path $LogDir 'uninstall-dialog'
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $path = Join-Path $folder $Name
        $bitmap = [UninstallUi]::Capture($Window)
        try {
            $image = [System.Drawing.Image]::FromHbitmap($bitmap)
            try { $image.Save($path, [System.Drawing.Imaging.ImageFormat]::Png) } finally { $image.Dispose() }
        } finally {
            [void][UninstallUi]::DeleteObject($bitmap)
        }
        Write-Host "    screenshot $Name ($((Get-Item $path).Length) bytes)"
    } catch {
        Write-Host "    (no screenshot $Name`: $($_.Exception.Message))"
    }
}

function Show-WindowText([IntPtr]$Window) {
    (Get-WindowText $Window) -split "`n" | ForEach-Object { Write-Host "    | $_" }
}

function Wait-UninstallerGone([int]$Seconds = 180) {
    Wait-Until { @(Get-UninstallerProcessIds).Count -eq 0 } $Seconds
    Assert-True (@(Get-UninstallerProcessIds).Count -eq 0) 'the uninstaller has ended'
}

# The database epoch the stations see (GET /api/sync/changes): a new database or a restore gives a new one.
function Get-Epoch([string]$Token) {
    (Get-Json '/api/sync/changes?scope=reception&since=0&limit=1' $Token).epoch
}

function Show-LogLines([string]$Path, [string]$Pattern) {
    @(Get-Content $Path -ErrorAction SilentlyContinue | Where-Object { $_ -match $Pattern }) | ForEach-Object { Write-Host "    $_" }
}

$exitCode = 0
try {
    Write-Step "Runner: $([Environment]::OSVersion.VersionString), PostgreSQL already on the runner: $((Get-Service postgresql* -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name) ($($_.Status))" }) -join ', ')"
    Get-ChildItem $InstallersDir -Filter *.exe | ForEach-Object { Write-Host ("  {0} {1:N1} MB" -f $_.Name, ($_.Length / 1MB)) }

    # 1. Fresh server install ------------------------------------------------------------------------------------
    Write-Step '1. Server setup (fresh install, silent)'
    $code = Invoke-Setup $serverSetup 'server-install.log'
    Assert-True ($code -eq 0) 'server setup exit code 0'
    Assert-ServerRunning 'fresh install'

    $db = Get-CimInstance Win32_Service -Filter "Name='TitanFitDatabase'"
    $server = Get-CimInstance Win32_Service -Filter "Name='TitanFitServer'"
    Assert-True ($db.StartName -eq 'NT AUTHORITY\NetworkService') "database service account: $($db.StartName)"
    Assert-True ($server.StartName -eq 'LocalSystem') "server service account: $($server.StartName)"
    Assert-True ($server.PathName -eq "`"$appDir\Server\Gym.Api.exe`"") "server service path: $($server.PathName)"
    Assert-True ([System.Diagnostics.EventLog]::SourceExists('Gym.Api')) 'event log source Gym.Api registered by the setup'
    $failure = (& sc.exe qfailure TitanFitServer) -join ' '
    Assert-True ($failure -match 'RESTART') 'server service restarts on failure'
    $depends = (Get-Service TitanFitServer).ServicesDependedOn.Name
    Assert-True ($depends -contains 'TitanFitDatabase') 'server service depends on the database service'

    $dbListen = @(Get-NetTCPConnection -State Listen -LocalPort 5433 -ErrorAction SilentlyContinue | ForEach-Object LocalAddress | Sort-Object -Unique)
    Assert-True ($dbListen.Count -gt 0 -and -not ($dbListen | Where-Object { $_ -notin '127.0.0.1', '::1' })) "database listens on localhost:5433 only ($($dbListen -join ', '))"
    $apiListen = @(Get-NetTCPConnection -State Listen -LocalPort 5080 -ErrorAction SilentlyContinue | ForEach-Object LocalAddress | Sort-Object -Unique)
    Assert-True ($apiListen -contains '0.0.0.0') "API listens on 0.0.0.0:5080 ($($apiListen -join ', '))"

    $acl = Get-Acl $serverJson
    $sids = @($acl.Access | ForEach-Object { $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value } | Sort-Object -Unique)
    Assert-True ($acl.AreAccessRulesProtected) 'server.json does not inherit permissions'
    Assert-True (($sids -join ',') -eq 'S-1-5-18,S-1-5-32-544') "server.json readable only by SYSTEM and Administrators ($($sids -join ','))"
    $connection = Get-AppConnection
    Assert-True ($connection.Port -eq '5433' -and $connection.Username -eq 'titanfit' -and $connection.Password.Length -ge 32) 'server.json: titanfit role on port 5433 with a generated password'
    $adminAcl = @((Get-Acl (Join-Path $dataRoot 'database-admin.json')).Access | ForEach-Object { $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value } | Sort-Object -Unique)
    Assert-True (($adminAcl -join ',') -eq 'S-1-5-18,S-1-5-32-544') 'database-admin.json readable only by SYSTEM and Administrators'
    $dataAcl = @((Get-Acl (Join-Path $dataRoot 'pgdata')).Access | ForEach-Object { $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value } | Sort-Object -Unique)
    Assert-True (-not ($dataAcl | Where-Object { $_ -in 'S-1-5-32-545', 'S-1-5-11', 'S-1-1-0' })) "pgdata not readable by Users / Everyone ($($dataAcl -join ','))"

    $rule = Get-NetFirewallRule -Name 'TitanFit-Server-TCP-5080'
    $address = $rule | Get-NetFirewallAddressFilter
    $port = $rule | Get-NetFirewallPortFilter
    Assert-True ($rule.Enabled -eq 'True' -and $rule.Direction -eq 'Inbound' -and $rule.Action -eq 'Allow') 'firewall rule: inbound allow'
    Assert-True ($port.Protocol -eq 'TCP' -and $port.LocalPort -eq '5080') 'firewall rule: TCP 5080'
    Assert-True ($address.RemoteAddress -eq 'LocalSubnet') "firewall rule: remote address $($address.RemoteAddress)"
    Assert-True ("$($rule.Profile)" -eq 'Domain, Private') "firewall rule: profiles $($rule.Profile)"
    $udpRule = Get-NetFirewallRule -Name 'TitanFit-Server-UDP-5081'
    $udpAddress = $udpRule | Get-NetFirewallAddressFilter
    $udpPort = $udpRule | Get-NetFirewallPortFilter
    Assert-True ($udpRule.Enabled -eq 'True' -and $udpRule.Direction -eq 'Inbound' -and $udpRule.Action -eq 'Allow') 'discovery firewall rule: inbound allow'
    Assert-True ($udpPort.Protocol -eq 'UDP' -and $udpPort.LocalPort -eq '5081') 'discovery firewall rule: UDP 5081'
    Assert-True ($udpAddress.RemoteAddress -eq 'LocalSubnet' -and "$($udpRule.Profile)" -eq 'Domain, Private') "discovery firewall rule: $($udpAddress.RemoteAddress), $($udpRule.Profile)"
    Assert-Discovery 'fresh install'

    foreach ($tool in 'pg_dump', 'pg_restore', 'psql') { Assert-True (Test-Path "$pgBin\$tool.exe") "$tool.exe installed" }
    Assert-True (Test-Path "$appDir\Admin\Gym.Admin.exe") 'Admin app installed (default component)'
    Assert-True ((Test-Path "$startMenu\TitanFit Admin.lnk") -and (Test-Path "$desktop\TitanFit Admin.lnk")) 'Admin app shortcuts (Start menu + desktop)'
    $kioskLink = "$startMenu\TitanFit Attendance.lnk"
    Assert-True (Test-Path $kioskLink) 'Staff attendance kiosk shortcut (Start menu): TitanFit Attendance'
    $kioskShortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($kioskLink)
    Assert-True (($kioskShortcut.TargetPath -eq "$appDir\Admin\Gym.Admin.exe") -and ($kioskShortcut.Arguments -eq '--attendance-kiosk')) "Staff attendance kiosk shortcut runs $($kioskShortcut.TargetPath) $($kioskShortcut.Arguments)"
    Assert-SelfTest "$appDir\Admin\Gym.Admin.exe" @('SkiaSharp native library', 'HarfBuzz native library', 'Dashboard chart', 'OpenCV native library')
    Assert-True ((Get-Content -Raw $stationJson | ConvertFrom-Json).serverUrl -eq 'http://localhost:5080') 'station.json for the Admin app on the server: http://localhost:5080'
    $dataRootAcl = Get-Acl $dataRoot
    $script:dataRootSddl = $dataRootAcl.Sddl
    Assert-True (@($dataRootAcl.Access | Where-Object { -not $_.IsInherited }).Count -eq 0 -and (Get-Sids $dataRoot) -notcontains 'S-1-5-4') "%ProgramData%\TitanFit: only the entries inherited from ProgramData, none for Interactive ($((Get-Sids $dataRoot) -join ','))"
    Assert-StationJsonAcl 'written by the Server setup'
    Assert-StandardUserSaves 'Admin PC, fresh Server setup'

    $locale = Invoke-Pg 'psql' @('-d', 'titanfit', '-At', '-c', "SELECT pg_encoding_to_char(encoding) || ' ' || datlocprovider::text || ' ' || coalesce(datlocale, '') FROM pg_database WHERE datname = 'titanfit'")
    Assert-True ("$locale".Trim() -eq 'UTF8 b C.UTF-8') "database titanfit: encoding and locale '$("$locale".Trim())'"

    $status = Get-Json '/api/setup/status'
    Assert-True ($status.needsSetup -eq $true) 'GET /api/setup/status: needs the first admin'
    $created = Send-Json '/api/setup/admin' @{ fullName = $adminName; username = $adminUser; password = $adminPassword }
    Assert-True ($created.Status -eq 200 -and $created.Body.token) "POST /api/setup/admin creates the first admin (HTTP $($created.Status))"
    $again = Send-Json '/api/setup/admin' @{ fullName = 'Second'; username = 'second.admin'; password = $adminPassword }
    Assert-True ($again.Status -eq 409) "POST /api/setup/admin refused once an admin exists (HTTP $($again.Status))"
    Assert-Login 'fresh install'
    $plans = Get-Json '/api/plans' $created.Body.token
    Assert-True (@($plans).Count -ge 4) "migrations and default data: $(@($plans).Count) plans"

    # The daily exchange rate reminder: started at every logon with the Admin app; reads the rate status without a login
    # (from this PC only), and its non-UI check against this server before and after "Keep same rate".
    $reminderStart = Get-ReminderStart
    Assert-True ($reminderStart -eq "`"$appDir\Admin\Gym.Admin.exe`" --rate-reminder") "rate reminder starts at logon for every user (HKLM Run): $reminderStart"
    $reminder = Get-Json '/api/exchange-rates/reminder'
    Assert-True ($reminder.inputCurrency -eq 'Usd' -and $reminder.state -eq 'None') "GET /api/exchange-rates/reminder without a login: prices in $($reminder.inputCurrency), rate state $($reminder.state)"
    Assert-ReminderCheck 'no rate yet' @('PASS  server status: prices in Usd, rate none, state None', 'PASS  schedule at ')
    $rate = Send-Json '/api/exchange-rates' @{ sypPerUsd = 11500 } $created.Body.token
    Assert-True ($rate.Status -eq 201 -and $rate.Body.sypPerUsd -eq 11500) "POST /api/exchange-rates: today's rate 11500 (HTTP $($rate.Status))"
    $kept = Send-Json '/api/exchange-rates/keep' @{} $created.Body.token
    Assert-True ($kept.Status -eq 201 -and $kept.Body.kept -eq $true -and $kept.Body.sypPerUsd -eq 11500) "POST /api/exchange-rates/keep: the same rate kept for today (HTTP $($kept.Status))"
    Assert-ReminderCheck 'rate kept today' @('state Today', 'None (today''s rate was entered or kept)')

    # The staff attendance kiosk on the server PC (Start menu "TitanFit Attendance"): no login, this PC only.
    Assert-KioskCheck @('PASS  kiosk today: ', ' 0 in now, 0 recent punches', 'PASS  kiosk fingerprints: 0 staff templates')

    $dump = Join-Path $env:RUNNER_TEMP 'titanfit-smoke.dump'
    [void](Invoke-Pg 'pg_dump' @('-d', 'titanfit', '-Fc', '-f', $dump))
    $list = Invoke-Pg 'pg_restore' @('--list', $dump)
    Assert-True ((($list -join "`n") -match 'TABLE public members') -and (Get-Item $dump).Length -gt 1KB) "pg_dump backup + pg_restore --list ($((Get-Item $dump).Length) bytes)"
    Remove-Item $dump -Force

    # Daily backups: "Back up now" through the API writes a pg_dump file into the protected default folder, and the
    # restore helper brings the database back to it.
    $token = $created.Body.token
    $backupDir = Join-Path $dataRoot 'backups'
    Assert-True (((Get-Sids $backupDir) -join ',') -eq 'S-1-5-18,S-1-5-32-544') "backups folder readable only by SYSTEM and Administrators ($((Get-Sids $backupDir) -join ','))"
    $settings = Get-Json '/api/backups/settings' $token
    Assert-True ($settings.isDefaultFolder -and $settings.folder -eq $backupDir) "backup settings: default folder $($settings.folder), daily at $($settings.time), keep $($settings.keepLast)"
    Assert-True ($settings.resolvedPgDumpPath -eq "$pgBin\pg_dump.exe") "the server finds pg_dump: $($settings.resolvedPgDumpPath)"
    for ($try = 1; $try -le 5; $try++) {
        $backup = Send-Json '/api/backups' @{} $token
        if ($backup.Status -ne 409) { break }
        Start-Sleep -Seconds 5   # the daily job is running right now
    }
    Assert-True ($backup.Status -eq 200 -and $backup.Body.succeeded) "POST /api/backups (back up now): HTTP $($backup.Status), $($backup.Body.fileName) $($backup.Body.errorCode) $($backup.Body.error)"
    $backupFile = Join-Path $backupDir $backup.Body.fileName
    Assert-True ((Test-Path $backupFile) -and (Get-Item $backupFile).Length -gt 1KB -and $backup.Body.fileName -match '^titanfit-\d{8}-\d{4}(-\d+)?\.dump$') "backup file written: $backupFile ($((Get-Item $backupFile).Length) bytes)"
    Assert-True (((Get-Sids $backupFile) -join ',') -eq 'S-1-5-18,S-1-5-32-544') 'backup file readable only by SYSTEM and Administrators'
    $listed = Get-Json '/api/backups' $token   # Invoke-RestMethod returns a JSON array as one object: assign, then @()
    $listed = @($listed)
    Assert-True ($listed[0].name -eq $backup.Body.fileName) "GET /api/backups lists it first ($($listed.Count) backups)"
    $status = Get-Json '/api/backups/status' $token
    Assert-True ($status.warning -eq 'None' -and $status.lastSuccess.fileName -eq $backup.Body.fileName) "GET /api/backups/status: warning $($status.warning), next run $($status.nextRunAt)"
    $list = Invoke-Pg 'pg_restore' @('--list', $backupFile)
    Assert-True (($list -join "`n") -match 'TABLE public members') 'pg_restore --list reads the backup'

    # H2: the fingerprint key goes with every backup (a portable copy next to the dump), and the Admin app can export it
    # and import it back.
    $keyInfo = Get-Json '/api/backups/fingerprint-key' $token
    $keyCopy = [IO.Path]::ChangeExtension($backupFile, '.key')
    Assert-True (Test-Path $keyCopy) "fingerprint key copy next to the backup: $keyCopy"
    $copy = Get-Content -Raw $keyCopy | ConvertFrom-Json
    Assert-True ($copy.format -eq 'titanfit-fingerprint-key' -and $copy.keyId -eq $keyInfo.keyId -and $listed[0].hasFingerprintKey) "the copy holds the server's key $($keyInfo.keyId) (GET /api/backups: hasFingerprintKey $($listed[0].hasFingerprintKey))"
    Assert-True (((Get-Sids $keyCopy) -join ',') -eq 'S-1-5-18,S-1-5-32-544') 'key copy readable only by SYSTEM and Administrators'
    $exported = Get-Json '/api/backups/fingerprint-key/file' $token
    Assert-True ($exported.keyId -eq $keyInfo.keyId) "GET /api/backups/fingerprint-key/file exports key $($exported.keyId)"
    $import = Send-Json '/api/backups/fingerprint-key' @{ file = [Convert]::ToBase64String([IO.File]::ReadAllBytes($keyCopy)) } $token 'Put'
    Assert-True ($import.Status -eq 200 -and $import.Body.keyId -eq $keyInfo.keyId -and $import.Body.changed -eq $false) "PUT /api/backups/fingerprint-key: the same key again changes nothing (HTTP $($import.Status))"
    $badKey = Send-Json '/api/backups/fingerprint-key' @{ file = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('not a key')) } $token 'Put'
    Assert-True ($badKey.Status -eq 400 -and "$($badKey.Body)" -match 'fingerprint_key_invalid') "another file is refused (HTTP $($badKey.Status))"

    $marker = Send-Json '/api/plans' @{ days = 77; price = 777000; isActive = $true } $token
    Assert-True ($marker.Status -eq 201) "a plan added after the backup (HTTP $($marker.Status))"
    $restoreScript = Join-Path $appDir 'Setup\restore-backup.ps1'
    Add-ProgressLine "> restore-backup.ps1 -Force"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $restoreScript -BackupFile $backupFile -Force *>&1 | ForEach-Object { Write-Host "    $_" }
    Assert-True ($LASTEXITCODE -eq 0) "restore-backup.ps1 (Windows PowerShell 5.1) exit code $LASTEXITCODE"
    Assert-ServerRunning 'after the restore'
    $plansAfter = Get-Json '/api/plans?includeInactive=true' $token
    $plansAfter = @($plansAfter)
    Assert-True (-not ($plansAfter | Where-Object { $_.days -eq 77 })) "restored: the plan added after the backup is gone ($($plansAfter.Count) plans)"
    Assert-Login 'after the restore'
    Assert-True (@(Get-ChildItem $backupDir -Filter 'titanfit-before-restore-*.dump').Count -eq 1) 'the restore saved the data from before it'
    Assert-True ((Get-Content -Raw (Join-Path $dataRoot 'logs\restore.log')) -match 'Fingerprint key copied to') 'restore.log: the backup''s key copy handed to the server'
    Assert-True (-not (Test-Path (Join-Path $dataRoot 'keys\fingerprints-import.key'))) 'the server took the key copy at its start (fingerprints-import.key is gone)'
    $keyAfter = Get-Json '/api/backups/fingerprint-key' $token
    Assert-True ($keyAfter.keyId -eq $keyInfo.keyId) "the fingerprint key after the restore: $($keyAfter.keyId)"

    # 2. Upgrade (same setup again) -----------------------------------------------------------------------------
    Write-Step '2. Server setup again (upgrade over the running server)'
    $configHash = (Get-FileHash $serverJson).Hash
    Set-OldStationJsonAcl
    Assert-StandardUserCannotSave 'v0.5.0 permissions, before the upgrade'
    # With the Admin app's attendance kiosk and rate reminder running: the setup closes them before it replaces
    # Gym.Admin.exe (the reminder: server-setup.ps1 -Action stop; the kiosk: close-apps.ps1).
    $adminExe = "$appDir\Admin\Gym.Admin.exe"
    $kiosk = Start-OwnApp $adminExe @('--attendance-kiosk') 'the attendance kiosk (Gym.Admin.exe --attendance-kiosk), before the upgrade,'
    $reminder = Start-OwnApp $adminExe @('--rate-reminder') 'the rate reminder (Gym.Admin.exe --rate-reminder), before the upgrade,'
    $code = Invoke-Setup $serverSetup 'server-upgrade.log'
    Assert-True ($code -eq 0) 'upgrade exit code 0'
    $closeLines = Assert-ClosedByCloseApps $kiosk 'server-upgrade.log' 'the attendance kiosk'
    Assert-True (@($closeLines | Where-Object { $_ -match 'close-apps: ready to replace 2 file\(s\); closed 1 app\(s\)' }).Count -eq 1) 'close-apps.ps1 (server upgrade): the kiosk closed, then Gym.Api.exe and Gym.Admin.exe were free to replace'
    Assert-True ($reminder.HasExited -and @(Get-Content (Join-Path $LogDir 'server-upgrade.log') | Where-Object { $_ -match "Stopping the exchange rate reminder \(process $($reminder.Id)\)" }).Count -eq 1) 'the rate reminder stopped by the upgrade (server-setup.ps1 -Action stop)'
    Assert-StationJsonAcl 'the existing file kept by the Server setup upgrade'
    Assert-StandardUserSaves 'after the Server setup upgrade'
    Assert-ServerRunning 'after upgrade'
    Assert-True ((Get-FileHash $serverJson).Hash -eq $configHash) 'server.json unchanged by the upgrade'
    Assert-True ((Get-Json '/api/setup/status').needsSetup -eq $false) 'data kept: the admin still exists'
    Assert-Login 'after upgrade'
    Assert-True (@(Get-NetFirewallRule -Name 'TitanFit-Server-TCP-5080').Count -eq 1) 'still exactly one firewall rule'
    Assert-True (@(Get-NetFirewallRule -Name 'TitanFit-Server-UDP-5081').Count -eq 1) 'still exactly one discovery firewall rule'
    Assert-Discovery 'after upgrade (the same server id)'
    Assert-True ((Get-ReminderStart) -eq $reminderStart) 'the rate reminder still starts at logon after the upgrade'

    # 3. Station setup ------------------------------------------------------------------------------------------
    Write-Step '3. Station setup (silent)'
    $before = Get-Content -Raw $stationJson
    $code = Invoke-Setup $stationSetup 'station-bad-url.log' @('/COMPONENTS="reception,cafeteria"', '/SERVERURL=not-a-url')
    Assert-True ($code -ne 0) "a bad /SERVERURL is refused (exit code $code)"
    Assert-True ((Get-Content -Raw $stationJson) -eq $before) 'station.json untouched by the refused setup'
    $code = Invoke-Setup $stationSetup 'station-no-app.log' @('/COMPONENTS=""', '/SERVERURL=http://gym-server:5080')
    Assert-True ($code -ne 0) "no app chosen is refused (exit code $code)"

    $code = Invoke-Setup $stationSetup 'station-install.log' @('/COMPONENTS="reception,cafeteria"', '/SERVERURL=http://gym-server:5080/')
    Assert-True ($code -eq 0) 'station setup exit code 0'
    $station = Get-Content -Raw $stationJson | ConvertFrom-Json
    Assert-True ($station.serverUrl -eq 'http://gym-server:5080') "station.json serverUrl = $($station.serverUrl)"
    Assert-True ($station.lastUsername -eq 'smoke.standard.user' -or $script:standardSkipped) 'station.json: the other fields are kept'
    Assert-StationJsonAcl 'after the Station setup'
    foreach ($app in 'Reception', 'Cafeteria') {
        Assert-True (Test-Path "$appDir\$app\Gym.$app.exe") "$app app installed"
        Assert-True ((Test-Path "$startMenu\TitanFit $app.lnk") -and (Test-Path "$desktop\TitanFit $app.lnk")) "$app shortcuts (Start menu + desktop)"
    }

    # The Visual C++ runtime for OpenCV (Reception camera): the setup ran vc_redist.x64.exe, or skipped it because the
    # installed runtime is at least the bundled one. Either way the runtime is registered afterwards.
    $vcLines = @(Get-Content (Join-Path $LogDir 'station-install.log') | Where-Object { $_ -match 'VC\+\+ runtime x64: ' } |
        ForEach-Object { ($_ -split 'VC\+\+ runtime x64: ', 2)[1] })
    $vcLines | ForEach-Object { Write-Host "    | $_" }
    $plan = @($vcLines | Where-Object { $_ -match '^installed \S+, bundled \d+(\.\d+){3}: (up to date|running)' })
    Assert-True ($plan.Count -eq 1) "station setup log: the VC++ runtime step ($($vcLines -join ' | '))"
    $null = $plan[0] -match '^installed (?<installed>\S+), bundled (?<bundled>[\d.]+): (?<action>up to date|running)'
    $vcStep = $Matches
    $bundled = [version]$vcStep.bundled
    if ($vcStep.action -eq 'running') {
        $result = @($vcLines | Where-Object { $_ -match '^vc_redist\.x64\.exe exit code (\d+)' })
        $vcCode = if ($result.Count -eq 1 -and $result[0] -match 'exit code (\d+)') { [int]$Matches[1] } else { -1 }
        Assert-True ($vcCode -in 0, 1638, 3010) "VC++ runtime step ran: installed $($vcStep.installed) was older than $bundled, vc_redist.x64.exe exit code $vcCode"
    } else {
        Assert-True ([version]$vcStep.installed -ge $bundled) "VC++ runtime step skipped correctly: installed $($vcStep.installed) >= bundled $bundled"
    }
    $registered = @()
    foreach ($key in 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64') {
        $value = Get-ItemProperty $key -ErrorAction SilentlyContinue
        if ($value -and $value.Installed -eq 1) {
            $rbld = if ($null -ne $value.Rbld) { $value.Rbld } else { 0 }
            $registered += [version]('{0}.{1}.{2}.{3}' -f $value.Major, $value.Minor, $value.Bld, $rbld)
        }
    }
    $registered = @($registered | Sort-Object -Descending)
    Assert-True ($registered.Count -gt 0 -and $registered[0] -ge $bundled) "VC++ runtime x64 registered: $($registered -join ', ') (bundled $bundled)"
    Assert-True (-not (Test-Path "$appDir\Reception\vc_redist.x64.exe") -and -not (Test-Path "$appDir\Setup\vc_redist.x64.exe")) 'vc_redist.x64.exe not left in the program folder'

    # The station apps' encrypted local databases (local-first): the setup locked the folder; each self-test opens or
    # creates its app's database with the DPAPI key of this PC (SQLCipher), and checks a wrong key is refused.
    $localDir = Join-Path $dataRoot 'local'
    Assert-True (Test-Path $localDir) '%ProgramData%\TitanFit\local created by the station setup'
    $localAcl = Get-Acl $localDir
    Assert-True ($localAcl.AreAccessRulesProtected) 'the local folder does not inherit permissions'
    $localSids = Get-Sids $localDir
    Assert-True (($localSids -join ',') -eq 'S-1-5-18,S-1-5-32-544,S-1-5-4') "the local folder: only SYSTEM, Administrators and Interactive ($($localSids -join ','))"
    Assert-True (-not ($localSids | Where-Object { $_ -in 'S-1-1-0', 'S-1-5-11', 'S-1-5-32-545', 'S-1-5-2' })) 'the local folder: not Everyone, Authenticated Users, Users or Network'

    Assert-SelfTest "$appDir\Reception\Gym.Reception.exe" @('OpenCV native library', 'Camera frame to member code', 'Member QR image', 'Check-in sounds', 'Local database (encrypted)', 'SkiaSharp native library', 'HarfBuzz native library', 'Dashboard chart')
    Assert-SelfTest "$appDir\Cafeteria\Gym.Cafeteria.exe" @('Receipt drawing', 'Receipt print document', 'Local database (encrypted)')
    $plainHeader = [Text.Encoding]::ASCII.GetBytes("SQLite format 3`0")
    foreach ($db in 'reception.db', 'cafeteria.db') {
        $file = Join-Path $localDir $db
        Assert-True (Test-Path $file) "$db created by the self-test"
        $head = New-Object byte[] 16
        $stream = [IO.File]::Open($file, 'Open', 'Read', 'ReadWrite')
        try { $null = $stream.Read($head, 0, 16) } finally { $stream.Dispose() }
        Assert-True (-not [Linq.Enumerable]::SequenceEqual([byte[]]$head, [byte[]]$plainHeader)) "$db is encrypted (no plain SQLite header)"
        Assert-True (((Get-Sids $file) -join ',') -eq 'S-1-5-18,S-1-5-32-544,S-1-5-4') "$db has the folder's permissions"
    }
    Assert-True (Test-Path (Join-Path $localDir 'station.key')) 'the database key (DPAPI, this PC only) is in the local folder'

    # The Station setup again over the installed one (upgrade), on a station.json as v0.5.0 left it, with the Cafeteria
    # app running: the setup closes our app itself (close-apps.ps1) before it replaces its file; nothing else is closed.
    Set-OldStationJsonAcl
    $cafeteria = Start-OwnApp "$appDir\Cafeteria\Gym.Cafeteria.exe" @() 'the Cafeteria app, before the upgrade,'
    $code = Invoke-Setup $stationSetup 'station-upgrade.log' @('/COMPONENTS="reception,cafeteria"', '/SERVERURL=http://gym-server:5080')
    Assert-True ($code -eq 0) 'station setup again (upgrade) exit code 0'
    $closeLines = Assert-ClosedByCloseApps $cafeteria 'station-upgrade.log' 'the Cafeteria app (station upgrade)'
    Assert-True (@($closeLines | Where-Object { $_ -match 'close-apps: ready to replace 2 file\(s\); closed 1 app\(s\)' }).Count -eq 1) 'close-apps.ps1 (station upgrade): only our app closed, then the files were free to replace'
    Assert-True ((Get-Content -Raw $stationJson | ConvertFrom-Json).serverUrl -eq 'http://gym-server:5080') 'station.json still has the server address'
    Assert-StationJsonAcl 'the existing file, after the Station setup upgrade'
    Assert-StandardUserSaves 'after the Station setup upgrade'

    # 4. Uninstall ----------------------------------------------------------------------------------------------
    Write-Step '4. Uninstall station and server (silent), each with one of its apps running'
    $cafeteria = Start-OwnApp "$appDir\Cafeteria\Gym.Cafeteria.exe" @() 'the Cafeteria app, before the station uninstall,'
    $kiosk = Start-OwnApp $adminExe @('--attendance-kiosk') 'the attendance kiosk, before the station uninstall,'
    Invoke-Uninstall $stationAppId 'station-uninstall.log'
    $closeLines = Assert-ClosedByCloseApps $cafeteria 'station-uninstall.log' 'the Cafeteria app (station uninstall)'
    Assert-True (-not $kiosk.HasExited -and @($closeLines | Where-Object { $_ -match 'Gym\.Admin\.exe' }).Count -eq 0) 'the station uninstall left the Admin app of the server setup running'
    Assert-True (-not (Test-Path "$appDir\Reception\Gym.Reception.exe") -and -not (Test-Path "$appDir\Cafeteria\Gym.Cafeteria.exe")) 'Reception and Cafeteria apps removed'
    Assert-True (Test-Path "$appDir\Admin\Gym.Admin.exe") 'Admin app of the server setup still there'
    Assert-True ((Get-Content -Raw $stationJson | ConvertFrom-Json).serverUrl -eq 'http://gym-server:5080') 'station.json kept'

    Invoke-Uninstall $serverAppId 'server-uninstall.log'
    $null = Assert-ClosedByCloseApps $kiosk 'server-uninstall.log' 'the attendance kiosk (server uninstall)'
    Assert-True (-not (Test-Path $adminExe)) 'Admin app removed'
    Assert-ServicesGone
    Assert-True (-not (Get-NetFirewallRule -Name 'TitanFit-Server-TCP-5080' -ErrorAction SilentlyContinue)) 'firewall rule removed'
    Assert-True (-not (Get-NetFirewallRule -Name 'TitanFit-Server-UDP-5081' -ErrorAction SilentlyContinue)) 'discovery firewall rule removed'
    Assert-True ($null -eq (Get-ReminderStart)) 'the rate reminder logon start removed (HKLM Run)'
    Assert-True (-not (Test-Path "$appDir\Server\Gym.Api.exe") -and -not (Test-Path "$pgBin\postgres.exe")) 'server and PostgreSQL program files removed'
    foreach ($kept in 'pgdata\PG_VERSION', 'server.json', 'database-admin.json', 'keys\jwt-signing.key', 'station.json', 'local\reception.db', 'local\station.key', "backups\$($backup.Body.fileName)") {
        Assert-True (Test-Path (Join-Path $dataRoot $kept)) "kept: %ProgramData%\TitanFit\$kept"
    }

    # 5. Reinstall on the kept data -----------------------------------------------------------------------------
    Write-Step '5. Server setup on the kept data (reinstall)'
    $code = Invoke-Setup $serverSetup 'server-reinstall.log' @('/COMPONENTS="server"')
    Assert-True ($code -eq 0) 'reinstall exit code 0'
    Assert-ServerRunning 'reinstall'
    Assert-True ((Get-Json '/api/setup/status').needsSetup -eq $false) 'the kept database is used again'
    Assert-Login 'reinstall'
    Assert-True ($null -eq (Get-ReminderStart)) 'server only (no Admin app): no rate reminder logon start'

    # 6. Station setup again, in Arabic ---------------------------------------------------------------------------
    Write-Step '6. Station setup again, in Arabic, on the kept station data'
    $code = Invoke-Setup $stationSetup 'station-reinstall-ar.log' @('/LANG=ar', '/COMPONENTS="reception,cafeteria"', '/SERVERURL=http://gym-server:5080')
    Assert-True ($code -eq 0) 'station setup (Arabic) exit code 0'
    Assert-StationJsonAcl 'after the Station setup again, in Arabic'
    Assert-True ((Test-Path (Join-Path $localDir 'reception.db')) -and (Test-Path (Join-Path $localDir 'station.key'))) 'the kept station database and key are still there'

    $uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall'
    $serverUninstaller = (Get-ItemProperty "$uninstallKey\$serverAppId").UninstallString.Trim('"')
    $stationUninstaller = (Get-ItemProperty "$uninstallKey\$stationAppId").UninstallString.Trim('"')

    # 7. Server uninstall dialog, English: unchecked option, the one warning, No, Cancel ---------------------------
    Write-Step '7. Server uninstall dialog (English): unchecked by default; ticked, Uninstall warns once; No goes back; Cancel removes nothing'
    $dialogLog = Join-Path $LogDir 'server-uninstall-dialog.log'
    Start-Process -FilePath $serverUninstaller -ArgumentList "/LOG=`"$dialogLog`"" | Out-Null
    $form = Wait-UninstallerWindow @('TSetupForm')
    Save-WindowImage $form 'server-en-1-dialog.png'
    Show-WindowText $form
    $text = Get-WindowText $form
    Assert-True ($text.Contains('Uninstall TitanFit Server') -and $text.Contains('The gym data stays in') -and $text.Contains('Also delete all gym data')) 'the dialog says what is removed and what stays, with the option "Also delete all gym data"'
    $option = Find-Control $form 'TNewCheckBox'
    Assert-True ([UninstallUi]::CheckState($option) -eq 0) 'the option is unchecked by default'
    [void][UninstallUi]::Click($option)
    Wait-Until { [UninstallUi]::CheckState($option) -eq 1 } 10
    Assert-True ([UninstallUi]::CheckState($option) -eq 1) 'the option can be ticked'
    Save-WindowImage $form 'server-en-2-ticked.png'
    [void][UninstallUi]::Click((Find-Control $form 'TNewButton' @('Uninstall')))
    $warning = Wait-UninstallerWindow @('#32770', 'TTaskDialogForm') @() 30
    Save-WindowImage $warning 'server-en-3-warning.png'
    Show-WindowText $warning
    $text = Get-WindowText $warning
    Assert-True ($text.Contains('Delete all gym data on this PC?') -and $text.Contains('backups') -and $text.Contains('This cannot be undone.')) "the one warning ($([UninstallUi]::ClassOf($warning))): what is deleted, the backups kept, cannot be undone"
    [void][UninstallUi]::Click((Find-Control $warning '' @('No') @(7)))
    Wait-Until { -not [UninstallUi]::IsWindow($warning) } 15
    Assert-True (-not [UninstallUi]::IsWindow($warning)) 'No closes the warning'
    Assert-True ([UninstallUi]::IsWindowVisible($form) -and [UninstallUi]::CheckState($option) -eq 1) 'No goes back to the dialog, the option still ticked'
    [void][UninstallUi]::Click((Find-Control $form 'TNewButton' @('Cancel')))
    Wait-UninstallerGone 60
    Assert-True (Test-Path "$uninstallKey\$serverAppId") 'Cancel: the server is still installed'
    Assert-ServerRunning 'after Cancel in the uninstall dialog'
    Assert-Login 'after Cancel in the uninstall dialog'
    Show-LogLines $dialogLog 'cancelled in the dialog'

    # 8. Server uninstall with /WIPEDATA ------------------------------------------------------------------------
    Write-Step '8. Server uninstall with /WIPEDATA (silent): the server data is deleted; the backups and the station data are kept'
    $token = (Send-Json '/api/auth/login' @{ username = $adminUser; password = $adminPassword }).Body.token
    $member = Send-Json '/api/members' @{ firstName = 'Wipe'; lastName = 'Smoke' } $token
    Assert-True ($member.Status -eq 201 -and $member.Body.id) "a member to wipe (HTTP $($member.Status))"
    $png = [Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==')
    $null = Invoke-RestMethod -Method Put -Uri "$api/api/members/$($member.Body.id)/photo" -Headers @{ Authorization = "Bearer $token" } `
        -ContentType 'image/png' -Body $png -SkipHttpErrorCheck -StatusCodeVariable photoStatus -TimeoutSec 30
    Assert-True ($photoStatus -eq 204 -and @(Get-ChildItem (Join-Path $dataRoot 'photos') -File -ErrorAction SilentlyContinue).Count -ge 1) "a member photo in %ProgramData%\TitanFit\photos (HTTP $photoStatus)"

    # A backup folder chosen outside the data folder, with a backup of the data before the wipe (to undo it later).
    $externalBackups = Join-Path $env:SystemDrive 'TitanFit-Backups-Smoke'
    New-Item -ItemType Directory -Force -Path $externalBackups | Out-Null
    $chosen = Send-Json '/api/backups/settings' @{ folder = $externalBackups; time = '02:00:00'; keepLast = 30 } $token 'Put'
    Assert-True ($chosen.Status -eq 200 -and $chosen.Body.folder -eq $externalBackups -and -not $chosen.Body.isDefaultFolder) "backup folder chosen outside the data folder: $($chosen.Body.folder) (HTTP $($chosen.Status))"
    for ($try = 1; $try -le 5; $try++) {
        $preWipe = Send-Json '/api/backups' @{} $token
        if ($preWipe.Status -ne 409) { break }
        Start-Sleep -Seconds 5
    }
    $preWipeFile = Join-Path $externalBackups $preWipe.Body.fileName
    Assert-True ($preWipe.Status -eq 200 -and $preWipe.Body.succeeded -and (Test-Path $preWipeFile)) "a backup before the wipe in the chosen folder: $preWipeFile"

    $oldEpoch = Get-Epoch $token
    Assert-True ([string]$oldEpoch -match '^[0-9a-f-]{36}$') "database epoch before the wipe: $oldEpoch"
    $backupsBefore = @(Get-ChildItem $backupDir -File | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Length)" })
    Assert-True ($backupsBefore.Count -ge 2) "the default backups folder holds $($backupsBefore.Count) files ($($backupsBefore -join ', '))"
    $serverOwned = @('pgdata', 'photos', 'keys', 'server.json', 'database-admin.json', 'backup-settings.json', 'backup-state.json',
        'logs\server-setup.log', 'logs\backup.log', 'logs\restore.log')
    $missing = @($serverOwned | Where-Object { -not (Test-Path (Join-Path $dataRoot $_)) })
    Assert-True ($missing.Count -eq 0) "before the wipe, the server's data is there: $($serverOwned -join ', ') $(if ($missing) { "(missing: $($missing -join ', '))" })"
    $stationOwned = @('station.json', 'local\reception.db', 'local\cafeteria.db', 'local\station.key') +
        @(if (Test-Path (Join-Path $dataRoot 'logs\vc_redist-x64.log')) { 'logs\vc_redist-x64.log' })
    $stationJsonHash = (Get-FileHash $stationJson).Hash
    $before = Join-Path $LogDir 'programdata-before-server-wipe'
    New-Item -ItemType Directory -Force -Path (Join-Path $before 'pgdata-log') | Out-Null
    Copy-Item (Join-Path $dataRoot 'logs\*') $before -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $dataRoot 'pgdata\log\*') (Join-Path $before 'pgdata-log') -ErrorAction SilentlyContinue

    Invoke-Uninstall $serverAppId 'server-uninstall-wipe.log' @('/WIPEDATA')
    Show-LogLines (Join-Path $LogDir 'server-uninstall-wipe.log') '/WIPEDATA|  \| |PowerShell exit code'
    Assert-ServicesGone
    Assert-True (-not (Get-NetFirewallRule -Name 'TitanFit-Server-TCP-5080' -ErrorAction SilentlyContinue)) 'firewall rule removed'
    Assert-True (-not (Get-NetFirewallRule -Name 'TitanFit-Server-UDP-5081' -ErrorAction SilentlyContinue)) 'discovery firewall rule removed'
    Assert-True (-not (Test-Path "$appDir\Server\Gym.Api.exe") -and -not (Test-Path "$pgBin\postgres.exe")) 'server and PostgreSQL program files removed'
    foreach ($name in $serverOwned) {
        Assert-True (-not (Test-Path (Join-Path $dataRoot $name))) "deleted: %ProgramData%\TitanFit\$name"
    }
    Assert-True (@(Get-ChildItem (Join-Path $dataRoot 'logs') -Filter 'rate-reminder-*.log' -ErrorAction SilentlyContinue).Count -eq 0) 'no rate reminder log left'
    $backupsAfter = @(Get-ChildItem $backupDir -File | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Length)" })
    Assert-True (($backupsAfter -join '|') -eq ($backupsBefore -join '|')) "kept: the backups folder and its $($backupsAfter.Count) files, unchanged"
    Assert-True (((Get-Sids $backupDir) -join ',') -eq 'S-1-5-18,S-1-5-32-544') 'the backups folder keeps its permissions (SYSTEM and Administrators)'
    $externalFiles = @(Get-ChildItem $externalBackups -File | Sort-Object Name | ForEach-Object Name)
    $expectedFiles = @($preWipe.Body.fileName, [IO.Path]::ChangeExtension($preWipe.Body.fileName, '.key')) | Sort-Object   # H2: the dump and its key copy
    Assert-True ((Test-Path $preWipeFile) -and ($externalFiles -join '|') -eq ($expectedFiles -join '|')) "kept: the chosen backup folder outside the data folder (${externalBackups}: $($externalFiles -join ', '))"
    foreach ($name in $stationOwned) {
        Assert-True (Test-Path (Join-Path $dataRoot $name)) "kept (the Station setup's): %ProgramData%\TitanFit\$name"
    }
    Assert-True ((Get-FileHash $stationJson).Hash -eq $stationJsonHash) 'station.json unchanged'
    Assert-True ((Test-Path "$appDir\Reception\Gym.Reception.exe") -and (Test-Path "$appDir\Cafeteria\Gym.Cafeteria.exe")) 'the station apps are still installed'

    # 9. Server setup after the wipe: a first install --------------------------------------------------------------
    Write-Step '9. Server setup after the wipe: new database, first admin again, new epoch; the pre-wipe backup restores'
    $code = Invoke-Setup $serverSetup 'server-after-wipe.log'
    Assert-True ($code -eq 0) 'server setup after the wipe: exit code 0'
    Assert-ServerRunning 'after the wipe'
    $setupLines = @(Get-Content (Join-Path $LogDir 'server-after-wipe.log') | Where-Object { $_ -match 'Creating a new PostgreSQL 17 database cluster|Superuser credentials saved|Server settings saved' })
    $setupLines | ForEach-Object { Write-Host "    $_" }
    $newCluster = @('Creating a new PostgreSQL 17 database cluster', 'Superuser credentials saved', 'Server settings saved') |
        Where-Object { $line = $_; @($setupLines | Where-Object { $_.Contains($line) }).Count -ge 1 }
    Assert-True (@($newCluster).Count -eq 3) 'the setup log: a new database cluster, a new superuser and new server settings'
    Assert-True ((Get-Json '/api/setup/status').needsSetup -eq $true) 'GET /api/setup/status: the first admin is needed again'
    $oldLogin = Send-Json '/api/auth/login' @{ username = $adminUser; password = $adminPassword }
    Assert-True ($oldLogin.Status -eq 401 -and -not $oldLogin.Body.token) "the old admin login no longer works (HTTP $($oldLogin.Status) $($oldLogin.Body.code))"
    $newPassword = 'Smoke-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
    $first = Send-Json '/api/setup/admin' @{ fullName = 'Admin After Wipe'; username = 'wipe.admin'; password = $newPassword }
    Assert-True ($first.Status -eq 200 -and $first.Body.token) "POST /api/setup/admin works again (HTTP $($first.Status))"
    $again = Send-Json '/api/setup/admin' @{ fullName = 'Second'; username = 'second.admin'; password = $newPassword }
    Assert-True ($again.Status -eq 409) "POST /api/setup/admin refused once the new admin exists (HTTP $($again.Status))"
    $newEpoch = Get-Epoch $first.Body.token
    Assert-True ([string]$newEpoch -match '^[0-9a-f-]{36}$' -and $newEpoch -ne $oldEpoch) "a new database epoch for the stations: $oldEpoch -> $newEpoch"
    $memberStatus = (Invoke-WebRequest -Uri "$api/api/members/$($member.Body.id)" -Headers @{ Authorization = "Bearer $($first.Body.token)" } -SkipHttpErrorCheck -TimeoutSec 20).StatusCode
    Assert-True ($memberStatus -eq 404) "the member from before the wipe is gone (HTTP $memberStatus)"
    $settings = Get-Json '/api/backups/settings' $first.Body.token
    Assert-True ($settings.isDefaultFolder -and $settings.folder -eq $backupDir) "backup settings back to the default folder ($($settings.folder))"
    $listed = Get-Json '/api/backups' $first.Body.token   # a JSON array comes back as one object: assign, then @()
    $listed = @($listed)
    Assert-True (@($listed | ForEach-Object { $_.name }) -contains $backup.Body.fileName) "GET /api/backups lists the kept backup from before the wipe ($($backup.Body.fileName))"
    Assert-True ((Get-FileHash $stationJson).Hash -eq $stationJsonHash) 'station.json still unchanged (the Admin app keeps the existing one)'
    Assert-StationJsonAcl 'kept by the Server setup after the wipe'
    Assert-True ((Get-ReminderStart) -eq "`"$appDir\Admin\Gym.Admin.exe`" --rate-reminder") 'the rate reminder starts at logon again (Admin app)'

    # Undo: the backup taken before the wipe brings the old data back.
    Add-ProgressLine "> restore-backup.ps1 -Force"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $restoreScript -BackupFile $preWipeFile -Force *>&1 | ForEach-Object { Write-Host "    $_" }
    Assert-True ($LASTEXITCODE -eq 0) "restore of the pre-wipe backup: exit code $LASTEXITCODE"
    Assert-ServerRunning 'after restoring the pre-wipe backup'
    Assert-Login 'after restoring the pre-wipe backup'
    $token = (Send-Json '/api/auth/login' @{ username = $adminUser; password = $adminPassword }).Body.token
    $memberStatus = (Invoke-WebRequest -Uri "$api/api/members/$($member.Body.id)" -Headers @{ Authorization = "Bearer $token" } -SkipHttpErrorCheck -TimeoutSec 20).StatusCode
    Assert-True ($memberStatus -eq 200) "the member from before the wipe is back (HTTP $memberStatus)"

    # 10. Station uninstall dialog, Arabic, with the wipe ------------------------------------------------------------
    Write-Step '10. Station uninstall dialog (Arabic): tick, Uninstall, the warning, Yes; local\ deleted, station.json kept, the server untouched'
    $serverFiles = @('pgdata\PG_VERSION', 'server.json', 'database-admin.json', 'keys\jwt-signing.key', 'logs\server-setup.log')
    $backupsBefore = @(Get-ChildItem $backupDir -File | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Length)" })
    $stationLog = @(if (Test-Path (Join-Path $dataRoot 'logs\vc_redist-x64.log')) { 'logs\vc_redist-x64.log' })
    $dialogLog = Join-Path $LogDir 'station-uninstall-dialog.log'
    Start-Process -FilePath $stationUninstaller -ArgumentList "/LOG=`"$dialogLog`"" | Out-Null
    $form = Wait-UninstallerWindow @('TSetupForm')
    Save-WindowImage $form 'station-ar-1-dialog.png'
    Show-WindowText $form
    $text = Get-WindowText $form
    Assert-True ($text.Contains('إزالة TitanFit Station') -and $text.Contains('حذف كل بيانات النادي')) 'the Arabic dialog with the option'
    $option = Find-Control $form 'TNewCheckBox'
    Assert-True ([UninstallUi]::CheckState($option) -eq 0) 'the option is unchecked by default (Arabic)'
    [void][UninstallUi]::Click($option)
    Wait-Until { [UninstallUi]::CheckState($option) -eq 1 } 10
    Save-WindowImage $form 'station-ar-2-ticked.png'
    [void][UninstallUi]::Click((Find-Control $form 'TNewButton' @('إزالة')))
    $warning = Wait-UninstallerWindow @('#32770', 'TTaskDialogForm') @() 30
    Save-WindowImage $warning 'station-ar-3-warning.png'
    Show-WindowText $warning
    $text = Get-WindowText $warning
    Assert-True ($text.Contains('هل تريد حذف بيانات النادي على هذا الجهاز؟') -and $text.Contains('لا يمكن التراجع عن هذا')) 'the one warning, in Arabic'
    [void][UninstallUi]::Click((Find-Control $warning '' @('Yes', 'نعم') @(6)))
    # The dialog run ends and starts the uninstaller again: /SILENT /SHOWRESULT /WIPEDATA, then the result message.
    $result = Wait-UninstallerWindow @('#32770', 'TTaskDialogForm') @($warning) 180
    Save-WindowImage $result 'station-ar-4-result.png'
    Show-WindowText $result
    $text = Get-WindowText $result
    Assert-True ($text.Contains('TitanFit Station') -and $text.Contains('station.json') -and $text.Contains('حُذفت')) 'the result message (Arabic): removed, data deleted, station.json kept'
    [void][UninstallUi]::Click((Find-Control $result '' @('OK', 'حسنا') @(1, 2)))
    Wait-UninstallerGone 60
    Show-LogLines $dialogLog 'Chosen in the dialog|Starting the uninstaller again'
    Show-LogLines ([IO.Path]::ChangeExtension($dialogLog, '.run.log')) '/WIPEDATA|  \| |PowerShell exit code'
    Assert-True (@(Get-Content $dialogLog | Where-Object { $_ -match 'Starting the uninstaller again: .+ /SILENT /SHOWRESULT /WIPEDATA' }).Count -eq 1) 'the dialog started the uninstaller again with /SILENT /SHOWRESULT /WIPEDATA'
    Assert-True (-not (Test-Path "$uninstallKey\$stationAppId")) 'the station is uninstalled'
    Assert-True (-not (Test-Path "$appDir\Reception\Gym.Reception.exe") -and -not (Test-Path "$appDir\Cafeteria\Gym.Cafeteria.exe")) 'the station apps are removed'
    Assert-True (-not (Test-Path $localDir)) 'deleted: %ProgramData%\TitanFit\local (encrypted databases, key, offline logins, outbox)'
    foreach ($name in $stationLog) { Assert-True (-not (Test-Path (Join-Path $dataRoot $name))) "deleted: %ProgramData%\TitanFit\$name" }
    Assert-True ((Get-FileHash $stationJson).Hash -eq $stationJsonHash) 'kept: station.json, unchanged'
    foreach ($name in $serverFiles) { Assert-True (Test-Path (Join-Path $dataRoot $name)) "the server's data untouched: $name" }
    Assert-True ((@(Get-ChildItem $backupDir -File | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Length)" }) -join '|') -eq ($backupsBefore -join '|')) 'the backups untouched'
    Assert-ServerRunning 'after the station wipe'
    Assert-Login 'after the station wipe'

    # 11. Station uninstall dialog, unticked: the plain uninstall through the dialog -------------------------------
    Write-Step '11. Station uninstall dialog (English), unticked: Uninstall shows no warning and keeps the station data'
    $code = Invoke-Setup $stationSetup 'station-install-plain.log' @('/COMPONENTS="reception,cafeteria"', '/SERVERURL=http://gym-server:5080')
    Assert-True ($code -eq 0 -and (Test-Path $localDir)) 'station setup again (English): exit code 0, the local folder made again'
    Assert-StationJsonAcl 'after the Station setup after the wipe'
    $marker = Join-Path $localDir 'smoke-marker.txt'
    Set-Content -Path $marker -Value 'station data' -Encoding ascii
    $stationJsonHash = (Get-FileHash $stationJson).Hash
    $stationUninstaller = (Get-ItemProperty "$uninstallKey\$stationAppId").UninstallString.Trim('"')
    $dialogLog = Join-Path $LogDir 'station-uninstall-plain-dialog.log'
    Start-Process -FilePath $stationUninstaller -ArgumentList "/LOG=`"$dialogLog`"" | Out-Null
    $form = Wait-UninstallerWindow @('TSetupForm')
    Save-WindowImage $form 'station-en-1-dialog.png'
    $option = Find-Control $form 'TNewCheckBox'
    Assert-True ([UninstallUi]::CheckState($option) -eq 0) 'the option is unchecked by default (Station, English)'
    [void][UninstallUi]::Click((Find-Control $form 'TNewButton' @('Uninstall')))
    # Unticked there is no warning: the next box is the result of the silent second run.
    $result = Wait-UninstallerWindow @('#32770', 'TTaskDialogForm') @() 180
    Save-WindowImage $result 'station-en-2-result.png'
    Show-WindowText $result
    $text = Get-WindowText $result
    Assert-True ($text.Contains("TitanFit Station was removed. The station's data and settings were kept in $dataRoot.")) 'no warning; the result: removed, the data kept'
    [void][UninstallUi]::Click((Find-Control $result '' @('OK') @(1, 2)))
    Wait-UninstallerGone 60
    Show-LogLines $dialogLog 'Chosen in the dialog|Starting the uninstaller again'
    Assert-True (@(Get-Content $dialogLog | Where-Object { $_ -match 'Starting the uninstaller again: .+ /SILENT /SHOWRESULT' -and $_ -notmatch '/WIPEDATA' }).Count -eq 1) 'the dialog started the uninstaller again with /SILENT /SHOWRESULT, without /WIPEDATA'
    Assert-True (-not (Test-Path "$uninstallKey\$stationAppId") -and -not (Test-Path "$appDir\Reception\Gym.Reception.exe")) 'the station is uninstalled'
    Assert-True ((Test-Path $marker) -and (Get-FileHash $stationJson).Hash -eq $stationJsonHash) 'kept: local\ (with its files) and station.json'
    Assert-ServerRunning 'after the plain station uninstall'

    # Restart Manager would close any program that has one of the files open (in CI: the runner's agent): never used.
    $rmLines = @(Get-ChildItem $LogDir -Filter *.log | Select-String -Pattern 'RestartManager' | ForEach-Object { "$($_.Filename): $($_.Line.Trim())" })
    Assert-True ($rmLines.Count -eq 0) "no setup used Restart Manager $(if ($rmLines) { "($(@($rmLines | Select-Object -First 3) -join ' | '))" })"

    $standardRan = if ($script:standardSkipped) { "SKIPPED ($script:standardSkipped)" } else { 'ran' }
    Write-Host "`nInstall smoke test passed: $script:checks checks. Standard user (non-admin) save checks: $standardRan."
} catch {
    Write-Host "::error::$($_.Exception.Message)"
    Add-ProgressLine "ERROR $($_.Exception.Message)"
    Write-Host $_.ScriptStackTrace
    $exitCode = 1
} finally {
    if ($script:standardToken) { $script:standardToken.Dispose() }
    if ($script:standardUserMade) {
        & net.exe user $standardUser /delete 2>&1 | Out-Null
        Write-Host "Deleted the temporary standard user $standardUser (net user exit code $LASTEXITCODE)"
    }
    Write-Step 'Collecting logs'
    $collect = Join-Path $LogDir 'programdata'
    New-Item -ItemType Directory -Force -Path $collect | Out-Null
    Copy-Item (Join-Path $dataRoot 'logs\*') $collect -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path (Join-Path $collect 'pgdata-log') | Out-Null
    Copy-Item (Join-Path $dataRoot 'pgdata\log\*') (Join-Path $collect 'pgdata-log') -ErrorAction SilentlyContinue
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = (Get-Date).AddHours(-1) } -ErrorAction SilentlyContinue |
        Where-Object { $_.ProviderName -match 'PostgreSQL|pg_ctl|TitanFit|Gym\.Api|\.NET Runtime|Application Error' } |
        ForEach-Object { "{0:u} {1} {2}: {3}" -f $_.TimeCreated, $_.LevelDisplayName, $_.ProviderName, ($_.Message -replace '\s+', ' ') } |
        Set-Content (Join-Path $LogDir 'application-events.txt')
    Get-ChildItem $LogDir -Recurse -File | ForEach-Object { Write-Host ("  {0} ({1:N0} bytes)" -f $_.FullName.Substring($LogDir.Length + 1), $_.Length) }
    $setupLog = Join-Path $collect 'server-setup.log'
    if (Test-Path $setupLog) {
        Write-Step 'server-setup.log'
        Get-Content $setupLog | Write-Host
    }
}
exit $exitCode
