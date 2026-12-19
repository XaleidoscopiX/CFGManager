param([switch]$NoRestore)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$localSdk = Join-Path $root '.tools\sdk10'
$dotnet = 'dotnet'
$settings = @{
    VSTEST_ARTIFACTS_DIRECTORY = (New-Item -ItemType Directory -Force -Path (Join-Path $root 'artifacts\tests')).FullName
    DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
    DOTNET_NOLOGO = '1'
}
if (Test-Path -LiteralPath (Join-Path $localSdk 'dotnet.exe')) {
    $dotnet = Join-Path $localSdk 'dotnet.exe'
    $settings.DOTNET_ROOT = $localSdk
    $settings.DOTNET_CLI_HOME = Join-Path $root '.tools\cli'
    $settings.NUGET_PACKAGES = Join-Path $root '.tools\nuget'
    $settings.PATH = "$localSdk;$env:PATH"
}
$previous = @{}
Push-Location -LiteralPath $root
try {
    foreach ($key in $settings.Keys) {
        $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $settings[$key], 'Process')
    }
    if (-not $NoRestore) {
        & $dotnet restore CFGManager.slnx --locked-mode -m:1
        if ($LASTEXITCODE) { throw 'Package restore failed.' }
    }
    & $dotnet test CFGManager.slnx -c Release --no-restore --disable-build-servers -m:1
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
finally {
    foreach ($key in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process')
    }
    Pop-Location
}
