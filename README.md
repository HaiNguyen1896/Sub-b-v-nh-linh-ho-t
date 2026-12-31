# BuVenhMoRong: bù vênh đường cũ + cạp mở rộng cho Civil 3D 2025 / 2026

![Mặt cắt mẫu](docs/mat-cat-mau.png)

## Cài và dùng

1. Đóng Civil 3D, giải nén `dist\BuVenhMoRong-1.0.0.zip`, bấm đúp `Cai-dat.bat` (gỡ: `Go-cai-dat.bat`).
2. Mở Civil 3D, tạo một Assembly, gõ **`BVM_CHEN`**, chọn phía rồi chọn Assembly.
3. Tạo corridor và gán target:

| Target | Loại | Bắt buộc |
|---|---|---|
| `EG_Surface` | Bề mặt đường cũ + địa hình | Có |
| `OldRoadEdge` | Alignment/polyline/feature line mép đường cũ | Không, mặc định `DefaultOldWidth` |
| `NewRoadEdge` | Alignment/polyline mép đường mới (Chạy BIM: mép ngoài cùng) | Không, mặc định `DefaultWidth` |
| `CaoDoMep` | Chạy BIM: feature line / 3D polyline / profile cao độ mép mặt đường | Không, mặc định `Slope` |
| `Ranh_01` … `Ranh_10` | Chạy BIM: alignment / polyline ranh cấp | Không, mặc định `Ranh_XX_Rong` |

| Lệnh | Việc làm |
|---|---|
| `BVM_CHEN` | Chèn subassembly (phải / trái / hai bên) |
| `BVM_CAUHINH` | Chọn Assembly hoặc subassembly, sửa thông số trong cửa sổ có hình mặt cắt vẽ lại theo số nhập, lưu vào Properties |
| `BVM_PALETTE` | Sinh `.atc` và thêm palette riêng vào Tool Palettes của profile hiện hành |

Có thể nhập `dist\BuVenhMoRong.pkt` bằng *Insert > Import Subassemblies* thay cho `BVM_CHEN`.

Thông số khác nhau theo đoạn tuyến: tạo mỗi kết cấu một Assembly (sửa bằng `BVM_CAUHINH`) rồi gán cho từng region của corridor.

![Hình mặt cắt assembly trong BVM_CAUHINH](docs/mat-cat-assembly.png)

**Mép đường cũ tham chiếu theo đối tượng (`OldRoadEdge`).** Khi tạo corridor, ở *Set All Targets*, gán cho `OldRoadEdge` một
alignment, polyline hoặc feature line vẽ theo mép đường cũ (vẽ trên bình đồ, theo mép nhựa hiện trạng). Tại mỗi cọc plugin đo
khoảng cách từ tim tới đối tượng đó làm bề rộng đường cũ, nên đoạn đường cũ rộng hẹp khác nhau tự đúng. Chỉ khi để trống target
mới dùng số cố định `DefaultOldWidth`. `NewRoadEdge` / `DefaultWidth` làm tương tự cho mép đường mới.

## Chạy BIM

Tab **Chạy BIM** trong `BVM_CAUHINH` (tham số `CheDo_BIM = Có`) dùng khi các cấp bù vênh đã được hoạch định và duyệt trên
trắc ngang: plugin **không tự chọn cấp theo ΔH** mà dựng đúng cấp theo các đường ranh bạn target.

![Mặt cắt Chạy BIM: cấp 1 → cấp 3 → cấp 2 → cạp](docs/mat-cat-bim.png)

- Khai báo như Chạy mới: BTN lớp mặt / móng, vật liệu, các cấp, kết cấu cạp mở rộng, đánh cấp (lề, taluy nếu bật).
- **Mép mặt đường**: target `NewRoadEdge` (bề rộng; không gán thì `DefaultWidth`) và `CaoDoMep` (target cao độ: feature line,
  3D polyline hoặc profile; không gán thì dùng `Slope`). Mặt đường dốc đều từ cao độ tim (đường đỏ) tới cao độ mép.
- **10 ranh cấp**: target `Ranh_01` … `Ranh_10` (bề rộng), không gán thì dùng số `Ranh_XX_Rong` (0 = không dùng).
  Mỗi ranh có `Ranh_XX_Loai` = loại kết cấu của đoạn từ ranh trước tới ranh đó; đoạn từ ranh cuối tới mép theo `Mep_Loai`.
  Loại: `0` = làm mới (cạp mở rộng), `1, 2, …` = cấp theo bảng cấp. Ranh tự xếp theo bề rộng, **loại chọn tùy ý**
  (cấp 1 → cấp 3 → cấp 2 → cấp 4 …). Polyline ranh kết thúc trước một cọc thì ở cọc đó ranh không dùng.
- **Cách hiểu đoạn**: loại chọn ở ranh nào áp cho đoạn **phía trong** ranh đó, từ ranh liền trước (hoặc từ tim) tới ranh đó.
  Ví dụ Ranh 1 = Cấp 1, Ranh 2 = Cấp 4, mép = Làm mới: tim → Ranh 1 cấp 1; Ranh 1 → Ranh 2 cấp 4; Ranh 2 → mép làm mới.
  Thứ tự lấy theo khoảng cách thực tại từng cọc; ranh mất ở cọc nào thì đoạn của nó nhập vào đoạn kế tiếp phía ngoài.
- Đoạn cấp k: dựng các lớp nguyên dày của cấp k dưới 2 lớp thảm, rồi lớp bù vênh của cấp k xuống mặt đường cũ (`EG_Surface`).
  Chỗ mặt cũ cao hơn đáy lớp nguyên dày thì cào bóc. Ranh giữa hai đoạn là đường đứng (điểm code `RanhCap`).
- Đoạn làm mới: kết cấu cạp (CPĐD loại 1, loại 2, K98), dưới là đắp K95 / đào nền, đánh cấp. Nằm ngoài cùng và `Co_LeTaluy = Có` thì có thêm lề + taluy;
  mép thuộc đoạn bù vênh thì không dựng lề, taluy (giống Chạy mới khi đường cũ rộng bằng đường mới).
- `OldRoadEdge` / `DefaultOldWidth` không dùng ở Chạy BIM.
- Xóa hoặc đổi thứ tự cấp trong cửa sổ thì loại của các ranh đi theo cấp đó; ranh trỏ vào cấp đã xóa báo "chưa chọn loại đoạn".

### Ví dụ: chỉ bù vênh cấp 1 trên toàn bề rộng bên trái

Không cần ranh nào: cả đoạn từ tim tới mép là một đoạn, loại của nó lấy theo dòng *Tới mép mặt đường*.

1. `BVM_CHEN` → `Trai` → chọn Assembly (bỏ qua nếu đã có subassembly trái).
2. `BVM_CAUHINH` → bấm vào **subassembly bên trái**, không bấm vào Assembly (bấm Assembly thì khi lưu ghi cho cả hai bên).
3. Mở tab **Chạy BIM** và nhập:

   | Ô | Giá trị |
   |---|---|
   | Bề rộng nửa đường mới | bề rộng từ tim tới mép trái (dùng khi không gán `NewRoadEdge`) |
   | Dốc ngang mặt đường | ví dụ `-0.02` (dùng khi không gán `CaoDoMep`) |
   | Ranh 1 … Ranh 10 | nên để `0` hết cho gọn. Ranh 1 mặc định là `3.5`, loại Cấp 1: giữ nguyên vẫn ra cùng kết quả vì hai đoạn cùng loại được gộp |
   | Tới mép mặt đường | **1. Cấp 1** (mặc định là *Làm mới*, phải đổi) |

4. Bấm **Lưu** khi tab Chạy BIM đang mở (tab đang mở là chế độ được lưu).
5. Trong *Set All Targets* của corridor, ở subassembly trái: gán `EG_Surface` (bắt buộc); `NewRoadEdge` = mép trái và
   `CaoDoMep` = cao độ mép trái nếu có. Để trống `Ranh_01` … `Ranh_10`: target đã gán được ưu tiên hơn số `0`. Rebuild.

Kết quả bên trái: `BTN_Mat`, `BTN_Mong`, `BTN_BuVenh` từ đáy thảm xuống mặt đường cũ, và `CaoBoc` ở chỗ mặt cũ cao hơn đáy thảm.
Không có cạp, lề, taluy. Lưu ý:

- Cấp 1 bị ép trên cả bề rộng nên BTN bù vênh dày theo thực tế, kể cả khi ΔH vượt 10 cm, và không có cảnh báo.
- Mép trái không nên vượt mép nhựa cũ: phần vượt ra cũng được bù vênh BTN xuống mặt đất tự nhiên. Có mở rộng thì đặt
  Ranh 1 = mép đường cũ, loại Cấp 1, và *Tới mép mặt đường* = Làm mới.

## Lề đất và taluy: nối subassembly riêng

Mặc định (`Co_LeTaluy = Không`) subassembly dừng ở mép mặt đường, không dựng lề đất và taluy. Bù vênh, cạp mở rộng, đắp / đào nền
và đánh cấp trong phạm vi mặt đường vẫn dựng như thường, cạnh ngoài là đường thẳng đứng tại mép.

1. Chèn subassembly bù vênh bằng `BVM_CHEN`.
2. Chọn subassembly lề / taluy của bạn trong Tool Palettes, đặt `Side` cùng phía, rồi bấm vào điểm **`ETW`** (mép mặt đường,
   đỉnh lớp BTN mặt) của subassembly bù vênh. Chỉ nối vào `ETW`: điểm này có số thứ tự cố định ở mọi cọc, các điểm khác thì không.
3. Gán target cho subassembly lề / taluy riêng (bề mặt tự nhiên…) trong *Set All Targets*. Sub nối theo mép thực tại từng cọc,
   kể cả khi mép lấy từ `NewRoadEdge`, `CaoDoMep`, và nối được cả khi mép thuộc đoạn bù vênh.

Khối lượng ngoài mép mặt đường (đắp lề, đắp / đào trong phạm vi taluy, đánh cấp dưới mái đắp) khi đó do subassembly riêng tính;
`DapNen_K95`, `DaoNen`, `DanhCap` ở đây chỉ gồm phần trong mép.

Muốn dựng lề + taluy ngay trong subassembly này như trước: tích *Dựng lề đất + taluy* trong `BVM_CAUHINH` (`Co_LeTaluy = Có`);
các ô `B_Le`, `Slope_Le`, `Mai_TaluyDap`, `Mai_TaluyDao`, `SearchWidth` chỉ có tác dụng khi đó. Khi đã bật thì không nối thêm sub taluy.
Subassembly chèn bằng bản cũ chưa có tham số này nên được coi là Không: rebuild sẽ mất lề, taluy cho tới khi bật lại.

## Quy tắc dựng hình

ΔH = đáy lớp BTN móng − mặt đường cũ. Bù vênh chia theo **cấp kết cấu**: mỗi điểm trên mặt cắt lấy cấp theo ΔH tại đó,
ranh giới hai cấp là đường đứng tại chỗ ΔH đúng bằng ngưỡng. Ngưỡng của một cấp = tổng chiều dày các lớp nguyên dày của cấp đó,
nên tại ranh giới, lớp bù vênh của cấp trước vừa đầy bằng lớp nguyên dày của cấp sau.

![Hình nêm bù vênh](docs/nem-bu-venh.png)

Danh sách vật liệu và danh sách cấp **tự định nghĩa** trong `BVM_CAUHINH` (nhóm *Vật liệu bù vênh*, *Các cấp bù vênh*):
thêm / xóa / đổi thứ tự cấp, mỗi cấp gồm các lớp nguyên dày (ghi dạng `HHBR 0.10 + CPDD_L1 0.15`, từ trên xuống) và một
vật liệu bù vênh. Sửa mã ở danh sách vật liệu thì mã trong các cấp đổi theo. Bảng lưu trong tham số chuỗi `BangCap_BuVenh` (JSON) của subassembly. Bảng mặc định theo KCTC loại 2:

| Cấp | ΔH | Lớp nguyên dày dưới 2 lớp thảm | Bù vênh |
|---|---|---|---|
| — | ΔH ≤ 0 | `CaoBoc` | — |
| 1 | 0 – 10 cm | — | BTN, tới 10 cm |
| 2 | 10 – 25 cm | HHBR 10 cm | HHBR, tới 15 cm |
| 3 | 25 – 37 cm | HHBR 10 cm + CPĐD loại 1 15 cm | CPĐD loại 1, tới 12 cm |
| 4 | ≥ 37 cm | HHBR 10 cm + CPĐD loại 2 27 cm | CPĐD loại 2, không giới hạn |

- Không bù vênh HHBR: xóa cấp 2, BTN bù vênh tới ngưỡng cấp 3 (25 cm). Không dùng CPĐD: xóa cấp 3, 4, HHBR bù vênh không giới hạn.
- Ràng buộc (cửa sổ báo đỏ khi sai): cấp đầu không có lớp nguyên dày; ngưỡng các cấp tăng dần; chiều dày > 0;
  mã vật liệu gồm chữ không dấu, số, `_`, không trùng, và mọi mã dùng trong cấp phải có trong danh sách vật liệu.
- `CaoTaoNham = Có`: ở cấp 1, chỗ bù vênh mỏng hơn `H_BTN_BuVenh_Min` được cào sâu thêm để đạt min. Mặc định tắt.
- `BVM_CAUHINH` hiện hình nêm này cùng hình mặt cắt assembly, vẽ lại theo số đang nhập.
- Đánh cấp chỉ áp dụng ở phần đắp, nơi dốc ngang tự nhiên ≥ `BenchingMinSlope` (20%).

Shape code: `BTN_Mat`, `BTN_Mong`, `CaoBoc`, `CPDD_L1_CapMoRong`, `CPDD_L2_CapMoRong`, `K98_CapMoRong`, `DapNen_K95`, `DanhCap`, `DaoNen`,
và theo bảng cấp: `<Mã>_TangCuong` (lớp nguyên dày), `<Mã>_BuVenh` (lớp bù vênh); với bảng mặc định là `BTN_BuVenh`,
`HHBR_TangCuong`, `HHBR_BuVenh`, `CPDD_L1_TangCuong`, `CPDD_L1_BuVenh`, `CPDD_L2_TangCuong`, `CPDD_L2_BuVenh`.
`DapNen_K95` đã gồm phần đắp trả bậc cấp; `DanhCap` là phần đào bậc.
Link code để tạo bề mặt: `Top`, `FG`, `Datum`, `DayKhuon`, `LeDat`, `TaluyDap`, `TaluyDao`.

## Chưa hỗ trợ

Siêu cao tự động (dốc ngang lấy từ `Slope`), rãnh dọc, cơ taluy, taluy nhiều mái dốc.

## Phát triển

- `.\build.ps1` build, chạy kiểm thử lõi và tạo bộ cài trong `dist`. Mặc định build .NET 8 theo API 2025 để một DLL chạy được trên cả .NET 8 lẫn .NET 10; cần gói NuGet `AutoCAD.NET` 25.0.1. Thư viện Civil (`AecBaseMgd`, `AeccDbMgd`) tự dò theo thứ tự: Civil 3D 2025 Object Enabler → Civil 3D 2025 đã cài → 2026 Object Enabler → 2026 đã cài; dòng `Thư viện Civil 3D: ...` khi build cho biết bản đã dùng. Nên build trên máy có bản 2025: DLL build theo 2026 có thể không nạp được trên 2025. Build theo bản Civil 3D đã cài: `-CivilRoot "...\AutoCAD 2026" -Tfm net10.0-windows`.
- Ảnh `docs\nem-bu-venh*.png`, `docs\mat-cat-assembly.png` vẽ bằng chính control của `BVM_CAUHINH`: `dotnet run --project tests\DocImages -- docs`.
- Khi Civil 3D đang khóa `out\bin`, build phép thử corridor với DLL ở chỗ khác: `-p:BvmBin=<thư mục>\`.
- Bản mới: tăng `<Version>` trong `src\BuVenhMoRong.csproj` rồi chạy lại `build.ps1`.
- `src/Core` là hình học thuần, không phụ thuộc Autodesk. `src/Civil` nối với corridor. Tham số khai báo một chỗ duy nhất trong `ParamCatalog`.
- **Thử trên corridor thật**: mở bản vẽ mới theo template Metric, `NETLOAD` lần lượt `out\bin\BuVenhMoRong.dll` và `out\e2e\CivilE2E.dll` (chọn *Load Once*), gõ `BVM_E2E`. Lệnh dựng tuyến, bề mặt, corridor 21 cọc, so diện tích từng shape với kết quả tính độc lập, rồi ghi `out\e2e\report.txt`.
- `tests\run-e2e.ps1` chạy phép thử đó không cần giao diện, nhưng chỉ được khi thư mục `out` nằm trong Trusted Locations (do `SECURELOAD`).
