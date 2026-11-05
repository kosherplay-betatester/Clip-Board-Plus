param([switch]$InputTest, [switch]$Demo, [switch]$Render, [switch]$Unattended)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
dotnet build (Join-Path $projectRoot 'ClipboardPlus\ClipboardPlus.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$exe = Join-Path $projectRoot 'ClipboardPlus\bin\Release\net10.0-windows10.0.19041.0\ClipboardPlus.exe'
if ($InputTest) { $arguments = @('--self-test', '--input-test', '--report', ('"' + (Join-Path $projectRoot 'artifacts\input-results.json') + '"')) }
elseif ($Render) { $arguments = @('--demo', '--render-proof', ('"' + (Join-Path $projectRoot 'artifacts\visual-current') + '"')) }
else { $arguments = @('--demo') }
if ($InputTest -and $Unattended) { $arguments += '--unattended-input' }
$process = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru
if ($Demo) { Write-Output "Demo PID: $($process.Id)"; exit }
$process.WaitForExit()
if ($InputTest) { Get-Content (Join-Path $projectRoot 'artifacts\input-results.json') -Raw | ConvertFrom-Json | Where-Object summary | ConvertTo-Json -Depth 4 }
if ($process.ExitCode -ne 0) { throw "UI verification failed ($($process.ExitCode))" }
