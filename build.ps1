# Build DLL -> kiểm thử lõi -> dist\BuVenhMoRong-<phiên bản>.zip (bộ cài mang sang máy khác) và .pkt
param([string]$CivilRoot = '', [string]$Tfm = '')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $props = @('-c', 'Release', '-nologo', '-v', 'q')
    if ($CivilRoot) { $props += "-p:CivilRoot=$CivilRoot" }
    if ($Tfm) { $props += "-p:Tfm=$Tfm" }
    dotnet build src\BuVenhMoRong.csproj @props; if ($LASTEXITCODE) { throw 'Build plugin lỗi' }
    dotnet build tests\CivilE2E\CivilE2E.csproj @props; if ($LASTEXITCODE) { throw 'Build phép thử corridor lỗi' }

    if (Test-Path dist) { Remove-Item dist -Recurse -Force }
    $ver = ([xml](Get-Content src\BuVenhMoRong.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ }
    $tam = Join-Path ([IO.Path]::GetTempPath()) "bvm-$PID"   # đường dẫn ngắn, tránh giới hạn 260 ký tự
    $zip = "dist\BuVenhMoRong-$ver.zip"; $bo = "$tam\BuVenhMoRong-$ver"; $c = "$bo\BuVenhMoRong.bundle\Contents"
    New-Item -ItemType Directory -Force dist, $c | Out-Null
    (Get-Content package\PackageContents.xml -Raw -Encoding UTF8).Replace('AppVersion="1.0.0"', "AppVersion=`"$ver`"") |
        Set-Content "$bo\BuVenhMoRong.bundle\PackageContents.xml" -Encoding UTF8
    Copy-Item out\bin\BuVenhMoRong.dll, package\BuVenhMoRong.png $c
    Copy-Item package\bo-cai\* $bo
    dotnet run --project tests\CoreTests -- pack out\bin\BuVenhMoRong.dll dist\BuVenhMoRong.pkt package\BuVenhMoRong.png
    if ($LASTEXITCODE) { throw 'Kiểm thử lõi không đạt' }
    Compress-Archive -Path $bo -DestinationPath $zip; Remove-Item $tam -Recurse -Force
    Get-FileHash $zip -Algorithm SHA256 | ForEach-Object { "$zip  SHA256 $($_.Hash)" }
} finally { Pop-Location }
