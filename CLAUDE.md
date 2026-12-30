# CLAUDE.md

Hướng dẫn cho Claude khi làm việc trong repo BuVenhMoRong. Đọc kèm `PROGRESS.md` (tiến độ, quyết định, việc đang dở).
Đây là dự án **riêng**, không liên quan repo TKDuong.

## Quy tắc trao đổi
- Luôn trả lời bằng **tiếng Việt**; comment trong code cũng viết tiếng Việt theo phong cách sẵn có.
- **Chỉ commit khi người dùng yêu cầu.** Không tự push.
- Claude không chạy được AutoCAD: sau mỗi thay đổi chỉ build + kiểm thử lõi, luôn báo rõ "build OK, **chưa chạy thử trong AutoCAD**".
- Người dùng yêu cầu "tìm lý do (chưa sửa)" thì chỉ phân tích, chờ đồng ý rồi mới sửa.
- Thay đổi hành vi / quy ước: ghi vào `README.md` (tài liệu người dùng) và `PROGRESS.md`.

## Dự án
Subassembly .NET cho Civil 3D 2025/2026: bù vênh đường cũ theo cấp kết cấu + cạp mở rộng, có chế độ "Chạy BIM".
- `src/Core/`: lõi hình học thuần (không phụ thuộc Autodesk), kiểm thử được độc lập.
  - `SectionSpec.cs`: thông số + `ParamCatalog` (danh mục tham số duy nhất cho subassembly, .atc, cửa sổ) + `ShapeCodes`.
  - `Leveling.cs`: bảng vật liệu / bảng cấp tự định nghĩa (`LevelingTable`, JSON trong tham số chuỗi `BangCap_BuVenh`).
  - `BimLayout.cs`: Chạy BIM - 10 ranh cấp, chia đoạn (`Resolve`).
  - `SectionBuilder.cs`: `Build` (Chạy mới, cấp theo ΔH) và `BuildBim` (cấp theo ranh); `SectionGraph` gộp điểm/link/shape.
  - `AtcWriter.cs`: sinh .atc / .pkt / palette.
- `src/Civil/`: `LevelingWideningSubassembly` (lớp Civil gọi; **không đổi tên lớp**), `SubassemblyParams` (đọc/ghi
  tham số), `SubassemblyImporter` (chèn từ .atc, dự phòng từ BasicLane), `EgSampler`.
- `src/Commands/PluginCommands.cs`: `BVM_CHEN`, `BVM_CAUHINH`, `BVM_PALETTE`.
- `src/UI/`: `ParamWindow` (WPF dựng bằng code: tab Chạy mới / Chạy BIM, bảng cấp, bảng ranh), `SectionDiagram`,
  `WedgeDiagram`, `DiagramKit`.
- `tests/CoreTests`: kiểm thử lõi (`dotnet run`). `tests/CivilE2E`: thử trên corridor thật bằng accoreconsole
  (`tests/run-e2e.ps1`). `tests/DocImages`: xuất ảnh `docs/*.png` và chụp cửa sổ để kiểm tra bố cục.
- Bên 0 = phải, 1 = trái (tham số `Side`). Hệ cục bộ: x ≥ 0 từ tim ra ngoài, y tính từ cao độ thiết kế.

## Build
- Cần .NET SDK 8 trở lên và thư viện Civil 3D 2025 hoặc 2026 (bản cài hoặc Object Enabler); `Refs.props` tự dò,
  ưu tiên 2025. Máy chỉ có bản 2026 thì DLL có thể không nạp được trên Civil 3D 2025.
- AutoCAD đang mở **khóa** `out\bin\BuVenhMoRong.dll` → build kiểm tra ra thư mục tạm:
  ```
  dotnet build src/BuVenhMoRong.csproj -nologo -v q -o <tạm>/bvm_auto
  dotnet build src/BuVenhMoRong.csproj -nologo -v q -p:Tfm=net10.0-windows -o <tạm>/bvm_n10
  dotnet build tests/CivilE2E/CivilE2E.csproj -nologo -v q "-p:BvmBin=<tạm>/bvm_auto/" "-p:OutDir=<tạm>/bvm_e2e/"
  dotnet restore src/BuVenhMoRong.csproj -v q        # sau khi build bản net10
  dotnet run --project tests/CoreTests
  dotnet run --project tests/DocImages -- docs                 # xuất lại ảnh tài liệu
  dotnet run --project tests/DocImages -- window <file.png> [bim]   # chụp cửa sổ BVM_CAUHINH
  ```
- Yêu cầu: 0 lỗi, 0 cảnh báo; CoreTests 0 sai.
- Đóng gói (AutoCAD phải đóng): `powershell -ExecutionPolicy Bypass -File .\build.ps1` → `dist\BuVenhMoRong-<ver>.zip` + `.pkt`.

## Lưu ý khi sửa code
- File dùng LF; `build.ps1` và `package/bo-cai/HUONG-DAN.txt` có BOM (HUONG-DAN.txt dùng CRLF) - giữ nguyên.
- Sửa bằng Edit; perl với đoạn có `$`, `{}` dễ hỏng → dùng file tạm + biến môi trường, có `or die`, grep kiểm tra lại.
- Thêm tham số: chỉ khai báo trong `ParamCatalog` (subassembly, .atc, dự phòng BasicLane, đọc/ghi đều đọc từ đó).
  Tham số mới phải có nhóm trong `ParamCatalog.Groups` hoặc nằm trong `BimNames` (CoreTests kiểm).
- Subassembly đã chèn bằng bản cũ có thể thiếu tham số: `SubassemblyParams.Write` tự thêm; đọc thì lấy mặc định.
- Target khai báo bằng code (`OnGetLogicalNames`), không nằm trong .atc.
- Tra API Civil khi không có tài liệu: đọc metadata `AeccDbMgd.dll` bằng System.Reflection.Metadata.
