# Starts a built RetroServer image, waits for its /health answer, then removes the container and its
# data volume again. Fails if the answer does not come within the time limit.
# Then it starts the image once more with no management address configured: a container has no certificate, as a
# PC without the .NET SDK has none, and the server must still start, on http://localhost:5000.
# Usage (from src):  ./eng/test-docker.ps1 [-Tag retroserver:local] [-Port 15000] [-Seconds 60]
param([string]$Tag = 'retroserver:local', [int]$Port = 15000, [int]$Seconds = 60)
$ErrorActionPreference = 'Stop'

$name = "retroserver-test-$PID"
# --rm removes the container when it stops; its anonymous /data volume is removed in finally.
$id = docker run -d --rm --name $name -p "127.0.0.1:${Port}:5000" $Tag
if ($LASTEXITCODE -ne 0) { throw "docker run failed ($LASTEXITCODE)" }

try {
    $deadline = (Get-Date).AddSeconds($Seconds)
    $answer = $null
    while ((Get-Date) -lt $deadline -and $answer -ne 'OK') {
        try { $answer = (Invoke-WebRequest -UseBasicParsing "http://127.0.0.1:$Port/health" -TimeoutSec 2).Content }
        catch { Start-Sleep -Milliseconds 500 }
    }

    if ($answer -ne 'OK') {
        docker logs $id
        throw "no /health answer from $Tag within $Seconds s"
    }

    Write-Host "$Tag answers /health with OK"
}
finally {
    $volumes = docker inspect -f '{{range .Mounts}}{{.Name}} {{end}}' $id
    docker stop -t 30 $id | Out-Null
    foreach ($v in ($volumes -split ' ')) { if ($v) { docker volume rm $v 2>$null | Out-Null } }
    # The container was started with --rm, and Docker removes its anonymous volume together with it,
    # so the "docker volume rm" above normally finds nothing and returns 1. PowerShell ends the script
    # with the exit code of the LAST native command, so that 1 turned a passed health check into a
    # failed CI step (the log read "answers /health with OK" and then "exit code 1", 24 November 2026).
    # A real failure never gets here: the health check and "docker run" throw before this point.
    $global:LASTEXITCODE = 0
}

# No address configured. "localhost" is inside the container, so the question is asked from inside, with bash alone.
$name = "retroserver-test-plain-$PID"
$id = docker run -d --rm --name $name -e Management__Urls= $Tag
if ($LASTEXITCODE -ne 0) { throw "docker run failed ($LASTEXITCODE)" }
try {
    $ask = 'exec 3<>/dev/tcp/127.0.0.1/5000 && printf "GET /health HTTP/1.0\r\n\r\n" >&3 && cat <&3'
    $deadline = (Get-Date).AddSeconds($Seconds)
    $answer = ''
    while ((Get-Date) -lt $deadline -and $answer -notmatch '200 OK') {
        $answer = (docker exec $name bash -c $ask 2>$null) -join ' '
        if ($answer -notmatch '200 OK') { Start-Sleep -Milliseconds 500 }
    }

    if ($answer -notmatch '200 OK') {
        docker logs $id
        throw "no /health answer on http://localhost:5000 from $Tag without a configured address within $Seconds s"
    }

    Write-Host "$Tag starts without a certificate"
}
finally {
    docker stop -t 30 $name 2>$null | Out-Null
    $global:LASTEXITCODE = 0
}
