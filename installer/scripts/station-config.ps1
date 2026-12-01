<#
    Writes %ProgramData%\TitanFit\station.json: { "serverUrl": "http://SERVER-PC:5080" }.
    Run by the TitanFit setups (Windows PowerShell 5.1, elevated). Other fields already in the file are kept.
    The file stays readable by every user of the PC (the apps read it); it holds no secret.

      -ServerUrl      http(s)://host[:port], no path
      -OnlyIfMissing  do nothing when station.json already exists (server setup, Admin app on the server PC)
      -LocalFolder    also create %ProgramData%\TitanFit\local, the Reception / Cafeteria app's encrypted database folder,
                      locked like the server's data folders: no inherited permissions; SYSTEM and Administrators full
                      control, the users signed in at this PC (Interactive, who run the apps) modify; nobody else
                      (not Everyone, not network logons). An existing folder keeps its files and gets these permissions.

    Exit code 0 = written (or kept), 2 = invalid URL.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ServerUrl,
    [string]$Path = (Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'TitanFit\station.json'),
    [switch]$OnlyIfMissing,
    [switch]$LocalFolder
)

$ErrorActionPreference = 'Stop'

$url = $ServerUrl.Trim().TrimEnd('/')
$uri = $null
$valid = [Uri]::TryCreate($url, [UriKind]::Absolute, [ref]$uri) -and
    ($uri.Scheme -eq 'http' -or $uri.Scheme -eq 'https') -and $uri.Host -and
    $uri.AbsolutePath -eq '/' -and -not $uri.Query -and -not $uri.Fragment -and -not $uri.UserInfo
if (-not $valid) {
    Write-Host "Invalid server address: '$ServerUrl'. Expected http://SERVER-PC:5080"
    exit 2
}

if ($OnlyIfMissing -and (Test-Path -LiteralPath $Path)) {
    Write-Host "Kept the existing $Path"
    exit 0
}

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path) | Out-Null

$settings = [ordered]@{ serverUrl = $url }
if (Test-Path -LiteralPath $Path) {
    try {
        $existing = [System.IO.File]::ReadAllText($Path) | ConvertFrom-Json
        foreach ($property in $existing.PSObject.Properties) {
            if ($property.Name -ne 'serverUrl') { $settings[$property.Name] = $property.Value }
        }
    } catch {
        Write-Host "The existing $Path is not valid JSON; it is replaced."
    }
}

$json = New-Object PSObject -Property $settings | ConvertTo-Json -Depth 10
[System.IO.File]::WriteAllText($Path, $json, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Wrote $Path (serverUrl = $url)"

if ($LocalFolder) {
    $local = Join-Path (Split-Path -Parent $Path) 'local'
    New-Item -ItemType Directory -Force -Path $local | Out-Null
    # SYSTEM (S-1-5-18) and Administrators (S-1-5-32-544) full control, Interactive (S-1-5-4) modify; nothing inherited.
    & icacls.exe $local /reset /T /C /Q | Out-Null
    & icacls.exe $local /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-4:(OI)(CI)M' /Q | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Could not set the permissions of $local (icacls exit code $LASTEXITCODE)"
        exit 3
    }
    & icacls.exe $local /setowner '*S-1-5-32-544' /T /C /Q | Out-Null
    Write-Host "Locked $local (SYSTEM, Administrators, Interactive)"
}
exit 0
