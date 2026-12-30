# BuVenhMoRong 1.0.0

**Plugin Civil 3D dựng mặt cắt cải tạo, nâng cấp đường: bù vênh mặt đường cũ và cạp mở rộng.**

## Giới thiệu

Khi cải tạo đường cũ, chiều dày bù vênh thay đổi theo từng cọc và từng vị trí trên mặt cắt. Người thiết kế phải tự xác định chỗ nào cào bóc, chỗ nào bù bằng bê tông nhựa (BTN), chỗ nào phải thêm lớp hỗn hợp nhựa bán rỗng (HHBR) hay cấp phối đá dăm (CPĐD).

BuVenhMoRong đưa việc này vào corridor. Tại mỗi cọc, plugin so mặt đường cũ với đáy lớp thảm thiết kế, tự chọn cấp kết cấu bù vênh theo chiều dày và dựng kết cấu phần mở rộng. Khi đường đỏ, bề mặt hoặc thông số thay đổi, chỉ cần rebuild corridor.

![Mặt cắt mẫu](docs/mat-cat-mau.png)

## Dành cho ai

Kỹ sư thiết kế đường dùng Civil 3D cho các dự án cải tạo, tăng cường mặt đường và mở rộng nền đường.

## Tính năng

**Bù vênh trên đường cũ**
- Cấp kết cấu theo chiều dày bù vênh, mặc định bốn cấp: bù vênh BTN → HHBR + bù vênh HHBR → HHBR + CPĐD loại 1 + bù vênh CPĐD loại 1 → HHBR + CPĐD loại 2 + bù vênh CPĐD loại 2. Chỗ mặt đường cũ cao hơn đáy thảm thì cào bóc.
- Danh sách vật liệu và các cấp tự định nghĩa: thêm, bỏ, đổi thứ tự cấp (ví dụ bỏ bù vênh HHBR, bỏ CPĐD), đổi chiều dày, thêm vật liệu khác; ngưỡng chuyển cấp tự suy ra nên kết cấu liền mạch.
- Chạy BIM: dựng lại đúng các cấp bù vênh đã duyệt trên trắc ngang. Target tới 10 đường ranh cấp và cao độ mép mặt đường; mỗi đoạn chọn cấp tùy ý (cấp 1 → cấp 3 → cấp 2…) hoặc làm mới; mặt đường dốc đều từ tim tới cao độ mép.
- Tùy chọn cào sâu thêm để lớp BTN bù vênh đạt chiều dày tối thiểu.
- Hình nêm minh họa ngay trong cửa sổ thông số, vẽ lại theo số đang nhập.

**Cạp mở rộng**
- Hai lớp thảm tăng cường trải đều trên phần cũ và phần mới.
- Kết cấu mới gồm CPĐD loại 1, CPĐD loại 2 và đất K98; mép khuôn thẳng đứng hoặc vát.
- Lề đất, taluy đào và taluy đắp tự bắt vào địa hình.
- Đánh cấp mái nền cũ ở phần đắp khi dốc ngang tự nhiên từ 20% trở lên (thay đổi được).

**Cửa sổ thông số**
- Chọn Assembly hoặc subassembly, nhập chiều dày các lớp, bề rộng, dốc ngang, lề, taluy, đánh cấp theo nhóm.
- Hình mặt cắt assembly có ghi kích thước và hình nêm bù vênh vẽ lại ngay khi đổi số; ô nhập sai được tô đỏ, chưa hợp lệ thì không lưu.
- Lưu thẳng vào Properties của mọi subassembly BuVenhMoRong trong Assembly, có thể rebuild corridor ngay.

**Khối lượng**
- Mỗi loại vật liệu là một shape có mã riêng (16 mã), để tách khối lượng bằng Compute Materials của Civil 3D.

## Cách hoạt động

ΔH là khoảng cách từ đáy lớp BTN móng xuống mặt đường cũ. Số liệu là mặc định, sửa được.

![Hình nêm bù vênh](docs/nem-bu-venh.png)

| ΔH | Cấp | Kết cấu dưới 2 lớp thảm |
|---|---|---|
| ≤ 0 | — | Cào bóc |
| 0 – 10 cm | 1 | Bù vênh BTN |
| 10 – 25 cm | 2 | HHBR 10 cm + bù vênh HHBR |
| 25 – 37 cm | 3 | HHBR 10 cm + CPĐD loại 1 15 cm + bù vênh CPĐD loại 1 |
| ≥ 37 cm | 4 | HHBR 10 cm + CPĐD loại 2 27 cm + bù vênh CPĐD loại 2 |

Ranh giới được tính tại đúng đỉnh gãy của bề mặt và giao điểm giữa các đường, không chia lưới theo bước cố định.

## Lệnh

| Lệnh | Công dụng |
|---|---|
| `BVM_CHEN` | Chèn subassembly bên phải, bên trái hoặc hai bên |
| `BVM_CAUHINH` | Sửa thông số subassembly, có hình mặt cắt vẽ lại theo số nhập |
| `BVM_PALETTE` | Thêm palette riêng vào Tool Palettes |

## Yêu cầu

- Windows 64-bit, Civil 3D 2025 hoặc 2026. Không chạy trên AutoCAD thường.
- Bản vẽ đơn vị mét.
- Dữ liệu bắt buộc: tuyến, đường đỏ và bề mặt hiện trạng phủ cả đường cũ lẫn địa hình hai bên.
- Dữ liệu tùy chọn: mép đường cũ và mép đường mới. Nếu không gán thì dùng bề rộng nhập sẵn.

## Giới hạn của bản 1.0.0

- Chưa tự lấy siêu cao. Dốc ngang nhập trong thông số.
- Chưa có rãnh dọc, cơ taluy và taluy nhiều mái dốc.
- Các máy cùng rebuild một bản vẽ đều phải cài plugin.
- **Trạng thái:** phần tính hình học đã qua kiểm thử tự động; chưa kiểm chứng trên dự án thật trong Civil 3D. Cần đối chiếu khối lượng trước khi đưa vào hồ sơ.
