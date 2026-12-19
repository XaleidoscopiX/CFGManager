$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSScriptRoot
Push-Location $base
try {
    $env:DOTNET_ROOT=Join-Path $base '.tools\sdk10'
    $env:PATH="$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME=Join-Path $base '.tools\cli'
    $env:NUGET_PACKAGES=Join-Path $base '.tools\nuget'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:DOTNET_NOLOGO='1'
    $stage=Join-Path $base ('artifacts\package-'+[Guid]::NewGuid().ToString('N'))
    $single=Join-Path $stage 'single'
    $portable=Join-Path $stage 'portable'
    dotnet publish src/CFGManager.Desktop -c Release -m:1 --disable-build-servers --no-restore -p:SmokeBuild=false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $single
    if($LASTEXITCODE){throw 'Single executable publish failed'}
    dotnet publish src/CFGManager.Desktop -c Release -m:1 --disable-build-servers --no-restore -p:SmokeBuild=false -o $portable
    if($LASTEXITCODE){throw 'Portable publish failed'}
    $dist=(New-Item -ItemType Directory -Path dist -Force).FullName
    $exe=Join-Path $dist 'CFGManager.exe'
    $zip=Join-Path $dist 'CFGManager-1.1.0-win-x64.zip'
    $docs=Join-Path $dist '使用说明.txt'
    $notices=Join-Path $dist 'ThirdPartyNotices.txt'
    $desktop=Get-ChildItem '.tools\nuget\microsoft.windowsdesktop.app.runtime.win-x64' -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $licenses=@('.tools\sdk10\LICENSE.txt','.tools\sdk10\ThirdPartyNotices.txt',(Join-Path $desktop.FullName 'LICENSE'))
    foreach($lib in 'wpf-ui','wpf-ui.abstractions'){
        $licenses+=".tools\nuget\$lib\4.2.0\LICENSE.md"
        $licenses+=".tools\nuget\$lib\4.2.0\ThirdPartyNotices.txt"
    }
    $terms=foreach($file in $licenses){[IO.File]::ReadAllText((Resolve-Path -LiteralPath $file).Path)}
    [IO.File]::WriteAllText($notices,($terms -join [Environment]::NewLine))
    Copy-Item -LiteralPath 'docs\使用说明.md' -Destination $docs
    Copy-Item -LiteralPath "$single\CFGManager.exe" -Destination $exe
    Copy-Item -LiteralPath $docs,$notices -Destination $portable
    $files=Get-ChildItem -LiteralPath $portable -File -Recurse
    if($files | Where-Object {$_.Name -match '\.(cfg|vcfg.*|vdf|pwa|backup|log|pdb)$|[0-9]{17}|^preferences.json$'}){
        throw 'Unexpected private data in package'
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($portable,"$stage\bundle.zip")
    Copy-Item -LiteralPath "$stage\bundle.zip" -Destination $zip
    $sums=Get-FileHash -LiteralPath $exe,$zip,$docs,$notices -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant()+'  '+(Split-Path $_.Path -Leaf) }
    [IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'),[string[]]$sums)
    Get-ChildItem -LiteralPath $dist | Select-Object Name,Length
    Write-Output $stage
} finally { Pop-Location }
