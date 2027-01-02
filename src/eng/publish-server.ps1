# Publishes RetroServer alone, without the RetroAdmin window, as one self-contained file for Linux or macOS and packs it
# with its settings file and the licence: RetroServer-<version>-<runtime>.tar.gz. Run it on the system it is for: macOS
# runs only a program signed on the spot, and tar keeps the mark that says "this is a program".
# Usage (from src):  ./eng/publish-server.ps1 -Runtime linux-x64 [-Version 1.2.3] [-Output publish]
param(
    [Parameter(Mandatory)][ValidateSet('linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')][string]$Runtime,
    [string]$Version = '0.1.0-dev',
    [string]$Output = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Output) { $Output = Join-Path $root 'publish' }
$name = "RetroServer-$Version-$Runtime"
$folder = Join-Path $Output $name

# The same switches as build.ps1, which says what each one is for.
dotnet publish (Join-Path $root 'RetroServer.Service') -c Release -r $Runtime --self-contained true -nodeReuse:false `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:SatelliteResourceLanguages=en -p:DebugType=none -p:GenerateDocumentationFile=false "-p:Version=$Version" -o $folder
if ($LASTEXITCODE -ne 0) { throw "publish failed ($LASTEXITCODE)" }

$loose = Get-ChildItem $folder -Recurse -File | Where-Object { $_.Name -notin 'RetroServer', 'appsettings.json' }
if ($loose) { throw "files beside the program: $($loose.Name -join ', ')" }

$says = & (Join-Path $folder 'RetroServer') --version
if ("$says" -notlike "RetroServer $Version*") { throw "the program says '$says', expected $Version" }
Write-Host $says

Copy-Item (Join-Path (Split-Path -Parent $root) 'LICENSE') $folder
tar -czf (Join-Path $Output "$name.tar.gz") -C $Output $name
if ($LASTEXITCODE -ne 0) { throw "tar failed ($LASTEXITCODE)" }
Write-Host "made $name.tar.gz"
