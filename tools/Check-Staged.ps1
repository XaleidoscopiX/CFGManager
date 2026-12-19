# Inspect the Git index only. Do not print matched lines or identifiers.
$ErrorActionPreference = 'Stop'
$paths = @(git -c core.quotepath=false ls-files --cached)
if ($LASTEXITCODE -ne 0) { throw 'Cannot list the Git index.' }
$privatePath = '(?i)(?:^|/)(userdata|Backups|Presets|Logs|Settings|LocalData|\.tools)(?:/|$)|\.(cfg|vcfg[^/]*|vdf|pwa|bak|txt|log|dmp|zip|exe|dll)$|[0-9]{17}'
if ($paths -match $privatePath) { throw 'Potential player data or binary in the index. Review staged files.' }
$pattern = '(^|[^0-9])7656119[0-9]{10}([^0-9]|$)|[uU]serdata[/\\]+[0-9]+|[[:alpha:]]:[/\\]+[Uu]sers[/\\]+[^/\\]+'
git grep --cached --quiet -I -E -e $pattern --
if ($LASTEXITCODE -eq 0) { throw 'Possible account ID or local user path. Review staged content.' }
if ($LASTEXITCODE -ne 1) { throw 'Could not inspect staged content.' }
Write-Output 'Staged privacy checks passed.'
