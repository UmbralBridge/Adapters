# Build an independent, trusted Windows x64 SDK/worker bundle and VLC package.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $out = (New-Item -ItemType Directory -Force 'tests/obj/adapter-bundle-v1').FullName
    dotnet restore --locked-mode
    if ($LASTEXITCODE) { throw 'Adapter restore failed' }
    dotnet run --project tests -c Release --no-restore -- --export-vlc "$out/vlc.json"
    if ($LASTEXITCODE) { throw 'Adapter verification failed' }
    $publish = Join-Path $out 'Worker'
    dotnet publish src/Host -c Release -r win-x64 --self-contained true -p:RestoreLockedMode=true -o $publish
    if ($LASTEXITCODE) { throw 'Host publish failed' }
    if (!(Test-Path "$publish/wasmtime.dll")) { throw 'Missing Wasmtime runtime' }
    Copy-Item "$publish/UmbralBridge.AdapterSdk.dll" $out
    $version = (Get-Content vlc/manifest.json -Raw | ConvertFrom-Json).version
    Copy-Item "$out/vlc.json" "tests/obj/vlc-$version.json"
    Write-Host "AdapterBundle: $out"
} finally { Pop-Location }
