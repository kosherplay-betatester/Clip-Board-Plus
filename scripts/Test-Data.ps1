$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
dotnet build (Join-Path $projectRoot 'ClipboardPlus\ClipboardPlus.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$report = Join-Path $projectRoot 'artifacts\data-test-results.json'
$exe = Join-Path $projectRoot 'ClipboardPlus\bin\Release\net10.0-windows10.0.19041.0\ClipboardPlus.exe'
$process = Start-Process -FilePath $exe -ArgumentList @('--data-test', ('"' + $report + '"')) -WindowStyle Hidden -PassThru
$process.WaitForExit()
Get-Content $report -Raw | ConvertFrom-Json | Where-Object summary | ConvertTo-Json -Depth 4
if ($process.ExitCode -ne 0) { throw 'Data tests failed' }
