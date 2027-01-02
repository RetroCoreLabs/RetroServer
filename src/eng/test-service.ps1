# Installs a built RetroServer as a service on THIS computer, proves that it runs with few rights, and removes it again.
# For the build machines on GitHub (Windows, Linux, macOS). It needs administrator rights and a free port 5000, and it
# deletes the service's data folder, so it stops when a RetroServer service or its data is there already.
# Usage (from src):  ./eng/test-service.ps1 -Program <path to RetroServer or RetroServer.exe>
param([Parameter(Mandatory)][string]$Program)
$ErrorActionPreference = 'Stop'
$Program = (Resolve-Path $Program).Path

if ($IsWindows) { $data = Join-Path $env:ProgramData 'RetroServer'; $folder = Join-Path $env:ProgramFiles 'RetroServer' }
elseif ($IsLinux) { $data = '/var/lib/retroserver'; $folder = '/opt/retroserver' }
else { $data = '/Library/Application Support/RetroServer'; $folder = '/Library/RetroServer' }
if ($IsMacOS) { $url = 'http://localhost:5050' } else { $url = 'http://localhost:5000' }
if ((Test-Path $data) -or (Test-Path $folder)) { throw "RetroServer is on this computer already ($data or $folder); nothing done." }

$failures = @()
function Check([string]$what, [bool]$ok, [string]$found = '') {
    Write-Host ("{0} {1}  {2}" -f ($ok ? 'ok  ' : 'FAIL'), $what, $found)
    if (-not $ok) { $script:failures += $what }
}
function Invoke-Server([string]$switch) {
    if ($IsWindows) { & $Program $switch } else { & sudo $Program $switch }
    return
}
function Show-Log {
    if ($IsWindows) { Get-WinEvent -LogName Application -MaxEvents 15 -ErrorAction SilentlyContinue | Format-List TimeCreated, ProviderName, Message | Out-String | Write-Host; sc.exe queryex RetroServer | Out-Host }
    elseif ($IsLinux) { sudo journalctl -u retroserver --no-pager -n 60 | Out-Host }
    else { sudo launchctl print system/com.retrocorelabs.retroserver | Out-Host; sudo cat "$data/service-errors.log" | Out-Host }
}

if (-not $IsWindows) {
    & $Program --install
    Check 'installing without administrator rights is refused' ($LASTEXITCODE -eq 1)
}

Invoke-Server '--install'
$installed = $LASTEXITCODE
if ($installed -ne 0) { Show-Log }
Check 'the install says the server answers' ($installed -eq 0) "exit code $installed"
$health = try { (Invoke-WebRequest "$url/health" -TimeoutSec 10).Content } catch { $_.Exception.Message }
Check 'the service answers' ($health -eq 'OK') $health

if ($IsWindows) {
    $service = Get-CimInstance Win32_Service -Filter "Name='RetroServer'"
    $owner = Invoke-CimMethod -InputObject (Get-CimInstance Win32_Process -Filter "ProcessId=$($service.ProcessId)") -MethodName GetOwner
    Check 'it runs as its own account' ($owner.User -eq 'RetroServer' -and $owner.Domain -eq 'NT SERVICE') "$($owner.Domain)\$($owner.User)"
    Check 'it starts with the computer' ($service.StartMode -eq 'Auto') $service.StartMode
    Check 'the program is where only an administrator can change it' ($service.PathName -eq "`"$folder\RetroServer.exe`"") $service.PathName
    $rights = (sc.exe qprivs RetroServer) -join ' '
    Check 'it may not act as another user' ($rights -match 'SeChangeNotifyPrivilege' -and $rights -notmatch 'Impersonate|AssignPrimary|Debug|Backup|Restore') ($rights -replace '\s+', ' ')
    $admins = (Get-LocalGroupMember -SID S-1-5-32-544).Name -join ', '
    Check 'its account is no administrator' ($admins -notmatch 'NT SERVICE') $admins
    $who = ((Get-Acl $data).Access | ForEach-Object { $_.IdentityReference.Value } | Sort-Object -Unique) -join ', '
    Check 'nobody else can read its data' ($who -eq 'BUILTIN\Administrators, NT AUTHORITY\SYSTEM, NT SERVICE\RetroServer') $who
}
else {
    $account = $IsLinux ? 'retroserver' : '_retroserver'
    $owner = (ps -axo 'user=,comm=' | Select-String '/RetroServer$' | ForEach-Object { ($_.Line.Trim() -split '\s+')[0] }) -join ', '
    if ($IsLinux) { $owner = (ps -o user:32= -p (systemctl show -p MainPID --value retroserver)).Trim() }
    Check 'it runs as its own account' ($owner -eq $account) $owner
    $groups = id -Gn $account
    Check 'its account is no administrator' ($groups -notmatch '\b(root|wheel|sudo|admin|docker)\b') $groups
    $state = $IsLinux ? (sudo stat -c '%U %a' $data) : (sudo stat -f '%Su %Lp' $data)
    Check 'nobody else can read its data' ($state -eq "$account 700") $state
    $state = $IsLinux ? (stat -c '%U %a' "$folder/RetroServer") : (stat -f '%Su %Lp' "$folder/RetroServer")
    Check 'the program is where only an administrator can change it' ($state -eq 'root 755') $state
    if ($IsLinux) {
        $status = sudo cat "/proc/$(systemctl show -p MainPID --value retroserver)/status"
        $caps = ($status | Select-String '^Cap(Prm|Eff|Bnd|Amb):').Line -join ' '
        Check 'it has no special rights' (($caps -replace 'Cap\w+:|\s|0', '') -eq '') ($caps -replace '\s+', ' ')
        Check 'it cannot gain rights' (($status -join "`n") -match 'NoNewPrivs:\s+1')
        sudo systemd-analyze security retroserver --no-pager | Select-Object -Last 1 | Out-Host
    }
}

function Test-Data([string]$file) { if ($IsWindows) { Test-Path (Join-Path $data $file) } else { sudo test -f "$data/$file"; $LASTEXITCODE -eq 0 } }
Check 'it writes its settings in its data folder' ((Test-Data 'appsettings.json') -and (Test-Data 'tnfs-config.json'))

# Signing in and saving: the storage settings are written by the service itself.
try {
    $login = Invoke-RestMethod "$url/api/v1/auth/login" -Method Post -ContentType 'application/json' -Body '{"username":"admin","password":"retroadmin"}' -TimeoutSec 30
    $token = $login.data.token
    $head = @{ Authorization = "Bearer $token" }
    $set = (Invoke-RestMethod "$url/api/v1/storage-folders/shared" -Headers $head).data
    $set.publicFolder = 'public'
    $saved = Invoke-RestMethod "$url/api/v1/storage-folders/shared" -Headers $head -Method Put -ContentType 'application/json' -Body ($set | ConvertTo-Json -Depth 8)
    Check 'a setting is saved' ($saved.success -eq $true) "$($saved.error.message)"
}
catch { Check 'a setting is saved' $false $_.Exception.Message }

# The commands of docs/SERVICE.md, "Share a folder of your own", tried as the service sees the computer.
if ($IsWindows) {
    $share = Join-Path ([IO.Path]::GetTempPath()) "retroserver-share-$PID"
    New-Item -ItemType Directory $share | Out-Null
    icacls $share /grant "NT SERVICE\RetroServer:(OI)(CI)RX" | Out-Null
    Check 'a folder is shared with it' ($LASTEXITCODE -eq 0 -and ((Get-Acl $share).Access.IdentityReference.Value -contains 'NT SERVICE\RetroServer'))
    Remove-Item $share -Recurse
}
elseif ($IsLinux) {
    function Test-AsService([string]$command) {
        $main = systemctl show -p MainPID --value retroserver
        sudo nsenter -t $main -m setpriv --reuid=retroserver --regid=retroserver --clear-groups sh -c $command 2>$null | Out-Null
        return $LASTEXITCODE -eq 0
    }
    sudo install -d -o retroserver -g retroserver /srv/retro
    Check 'a shared folder can be read' (Test-AsService 'ls /srv/retro')
    Check 'but not written, until that is allowed' (-not (Test-AsService 'touch /srv/retro/x'))
    Check 'home folders are hidden' (-not (Test-AsService "ls $HOME"))
    sudo mkdir -p /etc/systemd/system/retroserver.service.d
    "[Service]`nReadWritePaths=/srv/retro" | sudo tee /etc/systemd/system/retroserver.service.d/override.conf | Out-Null
    sudo systemctl daemon-reload; sudo systemctl restart retroserver
    Check 'then it can be written' (Test-AsService 'touch /srv/retro/x')
    sudo rm -r /srv/retro /etc/systemd/system/retroserver.service.d
    sudo systemctl daemon-reload
}
else {
    sudo mkdir -p /Users/Shared/Retro
    sudo chown _retroserver:_retroserver /Users/Shared/Retro
    sudo -u _retroserver touch /Users/Shared/Retro/x
    Check 'a shared folder can be written' ($LASTEXITCODE -eq 0)
    sudo rm -r /Users/Shared/Retro
}

Invoke-Server '--install'
Check 'installing again updates it' ($LASTEXITCODE -eq 0) "exit code $LASTEXITCODE"
$text = if ($IsWindows) { Get-Content (Join-Path $data 'appsettings.json') -Raw } else { (sudo cat "$data/appsettings.json") -join "`n" }
Check 'and keeps the settings' ($text -match '"PublicFolder"\s*:\s*"public"')

Invoke-Server '--uninstall'
Check 'the uninstall succeeds' ($LASTEXITCODE -eq 0) "exit code $LASTEXITCODE"
$left = try { (Invoke-WebRequest "$url/health" -TimeoutSec 3).Content } catch { 'nothing' }
Check 'nothing runs afterwards' ($left -ne 'OK') $left
Check 'the program is gone' (-not (Test-Path $folder))
Check 'the settings are kept' (Test-Data 'appsettings.json')

# Only on a build machine: the data this test made.
if ($IsWindows) { Remove-Item $data -Recurse -Force } else { sudo rm -rf $data }
if ($failures) { throw "$($failures.Count) check(s) failed: $($failures -join '; ')" }
Write-Host 'All checks passed.'
$global:LASTEXITCODE = 0
