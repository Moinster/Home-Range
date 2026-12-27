# Rebuilds the Unity app from the files in Assets/Art. Usage: tools\build.ps1 [-SkipSetup] [-SameArt]  (SameArt: pictures and models have not changed, so they are not imported again)
param([switch]$SkipSetup, [switch]$SameArt, [string]$Unity)
$root = Split-Path $PSScriptRoot
if (-not $Unity) { $Unity = @('C:\Program Files\Unity\Hub\Editor\6000.4.3f1\Editor\Unity.exe', 'C:\Program Files\Unity\Editor\6000.4.3f1\Editor\Unity.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1 }
if (-not $Unity) { 'Unity 6000.4.3f1 was not found. Pass its place with -Unity <path to Unity.exe>.'; exit 1 }
$null = New-Item -ItemType Directory -Force "$root\Logs"
& "$root\tools\r10\build.ps1"; if ($LASTEXITCODE) { exit 1 }
$method = if ($SkipSetup) { 'ProjectBuilder.Build' } else { 'ProjectBuilder.SetupAndBuild' }
$p = Start-Process $Unity -ArgumentList "-batchmode -quit -accept-apiupdate -projectPath `"$root`" -executeMethod $method $(if ($SameArt) { '-sameart' }) -logFile `"$root\Logs\build.log`"" -PassThru
$null = $p.Handle; $p.WaitForExit()      # not -Wait: that also waits for the compiler helper Unity leaves running
Select-String "$root\Logs\build.log" -Pattern 'error CS|\[setup\]|\[build\]|Exception|Shader error' | Select-Object -First 25 | ForEach-Object { $_.Line }
exit $p.ExitCode
