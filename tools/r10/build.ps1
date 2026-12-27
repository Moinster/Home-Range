# Builds the Bluetooth helper into the game's files. Uses the C# compiler of the .NET SDK and what comes with Windows; nothing is downloaded.
$here = $PSScriptRoot; $out = Join-Path (Split-Path (Split-Path $here)) 'Assets\StreamingAssets\R10'; $null = New-Item -ItemType Directory -Force $out
$sdk = Get-ChildItem 'C:\Program Files\dotnet\sdk' -Directory | Sort-Object { [version]($_.Name -replace '-.*') } | Select-Object -Last 1
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $gac = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL'; $meta = 'C:\Windows\System32\WinMetadata'
$refs = @("$fw\mscorlib.dll", "$fw\System.dll", "$fw\System.Core.dll", "$fw\System.Web.Extensions.dll") + (Get-ChildItem "$gac\System.Runtime\*\System.Runtime.dll", "$gac\System.Runtime.InteropServices.WindowsRuntime\*\*.dll", "$gac\System.Threading.Tasks\*\*.dll" | ForEach-Object FullName) + (@('Foundation', 'Devices', 'Storage') | ForEach-Object { "$meta\Windows.$_.winmd" })
$csc = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$list = @('/nologo', '/noconfig', '/nostdlib', '/target:exe', '/platform:x64', '/optimize', '/deterministic', '/langversion:9', "/out:$out\HomeRangeR10.exe") + ($refs | ForEach-Object { "/r:$_" }) + "$here\Program.cs" + "$here\Protocol.cs"
& dotnet $csc $list; if ($LASTEXITCODE) { exit $LASTEXITCODE }
Copy-Item "$here\THIRD-PARTY-NOTICES.txt" $out -Force; "[r10] built $out\HomeRangeR10.exe"
