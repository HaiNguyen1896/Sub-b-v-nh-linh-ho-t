# Cài / gỡ BuVenhMoRong. Người dùng bấm Cai-dat.bat hoặc Go-cai-dat.bat.
#   -ChiToi : chỉ cài cho người dùng hiện tại, không cần quyền quản trị
#   -ThuMuc : thư mục ApplicationPlugins khác (để kiểm thử)
param([switch]$Go, [switch]$ChiToi, [string]$ThuMuc, [switch]$DaNangQuyen)
$ErrorActionPreference = 'Stop'
$ten = 'BuVenhMoRong.bundle'
$nguon = Join-Path $PSScriptRoot $ten
$chung = Join-Path $env:ProgramData 'Autodesk\ApplicationPlugins'
$rieng = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'

function Xoa-Goi([string]$goc) {
    $p = Join-Path $goc $ten
    if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force; Write-Host "Đã gỡ $p" }
}

function Tim-Civil3D {
    foreach ($r in @(@('R25.0', '2025'), @('R25.1', '2026'))) {
        $k = "HKLM:\SOFTWARE\Autodesk\AutoCAD\$($r[0])"
        if (-not (Test-Path $k)) { continue }
        # Mã sản phẩm Civil 3D có dạng ACAD-x100:xxx
        $co = Get-ChildItem $k -ErrorAction SilentlyContinue |
            Where-Object { $_.PSChildName -match '^ACAD-.100' -or "$((Get-ItemProperty $_.PSPath).ProductName)" -match 'Civil 3D' }
        if ($co) { $r[1] }
    }
}

try {
    if (-not $Go -and -not (Test-Path -LiteralPath (Join-Path $nguon 'Contents\BuVenhMoRong.dll'))) {
        throw "Không thấy $ten cạnh file cài. Hãy giải nén toàn bộ file zip rồi chạy lại."
    }
    if (Get-Process acad -ErrorAction SilentlyContinue) { throw 'Civil 3D/AutoCAD đang mở. Hãy lưu bản vẽ, đóng lại rồi chạy lại.' }

    $dich = if ($ThuMuc) { $ThuMuc } elseif ($ChiToi) { $rieng } else { $chung }

    if (-not $DaNangQuyen -and -not $ThuMuc) {
        $nam = @(Tim-Civil3D)
        if ($nam.Count) { Write-Host "Tìm thấy Civil 3D $($nam -join ', ')." }
        elseif (-not $Go) { Write-Warning 'Không thấy Civil 3D 2025/2026 trên máy này. Vẫn cài, nhưng plugin chỉ chạy trên hai bản đó.' }
        # Phần của người dùng hiện tại phải làm trước khi nâng quyền (quản trị viên có thể là tài khoản khác)
        if ($Go -or -not $ChiToi) { Xoa-Goi $rieng }
        if ($Go) {
            $pal = Join-Path $env:APPDATA 'BuVenhMoRong'
            if (Test-Path -LiteralPath $pal) { Remove-Item -LiteralPath $pal -Recurse -Force; Write-Host "Đã gỡ $pal" }
        }
        $quanTri = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        $canChung = if ($Go) { Test-Path -LiteralPath (Join-Path $chung $ten) } else { -not $ChiToi }
        if ($canChung -and -not $quanTri) {
            Write-Host 'Cần quyền quản trị để ghi vào ProgramData. Hãy chọn Yes ở hộp thoại Windows.'
            $a = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -DaNangQuyen"
            if ($Go) { $a += ' -Go' }
            $p = Start-Process powershell.exe -Verb RunAs -ArgumentList $a -Wait -PassThru
            if ($p.ExitCode -ne 0) { throw 'Bước cần quyền quản trị không thành công.' }
            Write-Host $(if ($Go) { 'HOÀN TẤT: đã gỡ plugin.' } else { "HOÀN TẤT: đã cài vào $chung\$ten" })
            exit 0
        }
    }

    if ($Go) {
        Xoa-Goi $(if ($ThuMuc) { $ThuMuc } else { $chung })
        Write-Host 'HOÀN TẤT: đã gỡ plugin.'
        exit 0
    }

    # Chép sang tên tạm rồi mới thay bản cũ: lỗi giữa chừng không làm hỏng bản đang dùng
    New-Item -ItemType Directory -Force $dich | Out-Null
    $moi = Join-Path $dich 'BuVenhMoRong.moi'
    if (Test-Path -LiteralPath $moi) { Remove-Item -LiteralPath $moi -Recurse -Force }
    Copy-Item -LiteralPath $nguon -Destination $moi -Recurse
    # Bỏ dấu "tải từ Internet" trên file của chính plugin, nếu không .NET từ chối nạp DLL
    Get-ChildItem -LiteralPath $moi -Recurse -File | Unblock-File
    Xoa-Goi $dich
    Rename-Item -LiteralPath $moi -NewName $ten
    Write-Host "HOÀN TẤT: đã cài vào $(Join-Path $dich $ten)"
    exit 0
}
catch {
    Write-Host "LỖI: $($_.Exception.Message)" -ForegroundColor Red
    if ($DaNangQuyen) { Start-Sleep 6 }
    exit 1
}
