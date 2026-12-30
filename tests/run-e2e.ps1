# Thử plugin trên corridor thật bằng accoreconsole (không mở giao diện, không đụng cấu hình Civil 3D).
param([string]$CivilRoot = 'G:\Civil3d\AutoCAD 2026', [string]$Year = '2026')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $out = Join-Path $root "out\e2e-$Year"
New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\report.txt","$out\*.dwg" -ErrorAction SilentlyContinue
$env:BVM_OUT = $out; $env:BVM_DLL = "$root\out\bin\BuVenhMoRong.dll"
$tpl = Get-ChildItem "$env:LOCALAPPDATA\Autodesk\C3D $Year" -Recurse -Filter '*(Metric)*NCS*.dwt' | Select-Object -First 1 -ExpandProperty FullName
$fwd = { param($p) $p.Replace('\','/') }
@(
  "(command `"NETLOAD`" `"$(& $fwd $env:BVM_DLL)`")", "(command `"NETLOAD`" `"$(& $fwd "$root\out\e2e\CivilE2E.dll")`")",
  'BVM_E2E','QUIT','Y') | Set-Content "$out\run.scr" -Encoding Default
$p = Start-Process "$CivilRoot\accoreconsole.exe" -ArgumentList "/i `"$tpl`" /s `"$out\run.scr`" /product C3D /language en-US /p `"<<C3D_Metric>>`"" -RedirectStandardOutput "$out\console.txt" -PassThru -WindowStyle Hidden
if (-not $p.WaitForExit(100000)) { $p.Kill(); Write-Output 'QUÁ GIỜ' }
if (Test-Path "$out\report.txt") { Get-Content "$out\report.txt" -Encoding UTF8 } else { Get-Content "$out\console.txt" -Encoding Unicode | Select-Object -Last 40 }
