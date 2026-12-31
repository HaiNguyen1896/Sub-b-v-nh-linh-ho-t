# Tiến độ BuVenhMoRong

Cập nhật: 31/12/2026. Trạng thái: build OK (net8, net10, E2E), CoreTests 6797 đạt / 0 sai. `dist` mới gồm tới mục 7, **chưa đóng gói mục 8**.
**Chưa chạy thử trong AutoCAD** các phần ghi "chưa thử" dưới đây.

## Đã xong
1. **Tự nhận Civil 3D 2025/2026 khi build** (`Refs.props`).
2. **Hình nêm bù vênh** trong tài liệu và trong `BVM_CAUHINH`.
3. **Bù vênh theo cấp kết cấu** (KCTC loại 2): BV BTN → HHBR + BV HHBR → HHBR + CPĐD L1 + BV L1 → HHBR + CPĐD L2 + BV L2.
   Ngưỡng cấp = tổng chiều dày lớp nguyên dày; ranh giới cấp là đường đứng.
4. **`BVM_CAUHINH`**: sửa thông số của Assembly / subassembly đã chọn, hình mặt cắt vẽ lại theo số nhập.
   Đã bỏ hẳn bảng quy tắc theo lý trình (Km – Km, tuyến).
5. **Bảng vật liệu + bảng cấp tự định nghĩa** (thêm / xóa / đổi thứ tự cấp, ví dụ bỏ BV HHBR, bỏ CPĐD).
   Lưu JSON trong tham số chuỗi `BangCap_BuVenh`. Shape code `<Mã>_TangCuong`, `<Mã>_BuVenh`.
   Sửa mã vật liệu thì mã trong các cấp đổi theo (`ParamWindow.RenameInTiers`).
6. **Chạy BIM** (tab 2 trong `BVM_CAUHINH`, tham số `CheDo_BIM`): xem mục "Chạy BIM" trong README.
   - Cùng một subassembly, tab đang mở khi Lưu = chế độ.
   - Target mới: `CaoDoMep` (cao độ mép), `Ranh_01..Ranh_10` (bề rộng). `NewRoadEdge` = mép ngoài cùng.
   - Tham số: `Ranh_XX_Rong` (số dùng khi không gán target, 0 = không dùng), `Ranh_XX_Loai`, `Mep_Loai`
     (0 = làm mới / cạp, k = cấp k).
   - Đoạn cấp k dựng đúng cấp đã duyệt, không cảnh báo khi ΔH không khớp (người dùng chốt).
     Đáy bù vênh vẫn là `EG_Surface`. Mặt cũ cao hơn đáy lớp nguyên dày thì cào bóc.
   - Mép thuộc đoạn bù vênh: không dựng lề, taluy (giống Chạy mới khi đường cũ = đường mới).
7. **Sửa shape bị xoắn hình nơ** (người dùng gửi ảnh corridor, Chạy BIM cấp 1 | cấp 2, mảng `HHBR_BuVenh`): Civil 3D nối đỉnh
   shape theo chiều lưu của link đầu tiên; cạnh dùng chung với lớp vẽ trước bị ngược chiều nên shape xoắn (cả `BTN_Mong`,
   cả Chạy mới). `SectionGraph.StartForward` xoay danh sách để link đầu luôn thuận chiều; CoreTests mục 17 kiểm.
   Người dùng đã rebuild corridor thật và xác nhận mảng bù vênh cấp 2 tô kín (31/12/2026).
8. **Tách lề đất, taluy** (người dùng yêu cầu 31/12/2026, để nối subassembly lề / taluy riêng): tham số `Co_LeTaluy`
   (`SectionSpec.Verge`), mặc định Không = dừng thẳng đứng ở mép mặt đường; Có = dựng như trước.
   Điểm nối là `ETW`, luôn là điểm thứ 2 của mọi mặt cắt (`SectionBuilder.Pavement`; CoreTests mục 18 kiểm) - không chèn mark
   nào trước nó. **Chưa thử trong AutoCAD** (nối sub riêng, rebuild corridor cũ).

## Quy tắc chia đoạn Chạy BIM (đã giải thích cho người dùng)
- Loại chọn ở ranh nào áp cho **đoạn phía trong ranh đó**: từ ranh liền trước (hoặc từ tim) tới ranh đó.
  Đoạn từ ranh cuối tới mép theo `Mep_Loai`.
  Ví dụ: Ranh 1 = Cấp 1, Ranh 2 = Cấp 4 → tim–Ranh 1 là cấp 1, Ranh 1–Ranh 2 là cấp 4.
- Ranh xếp theo bề rộng thực tại từng cọc (không theo số thứ tự). Ranh mất ở một cọc thì đoạn của nó nhập vào đoạn
  kế tiếp phía ngoài. Hai đoạn liền cùng loại được gộp.
- Đã cân nhắc cách "mỗi cấp tham chiếu 2 ranh (từ – tới)": không khuyên dùng vì sinh hở / chồng đoạn mà không làm
  thêm được gì.

## Việc đang dở - làm tiếp
1. **Chờ người dùng trả lời**: có sửa phần hiển thị bảng ranh cho dễ hiểu không (giữ nguyên cách tính)?
   - mỗi dòng ghi "Ranh 1 → Ranh 2: [Cấp 4 ▾]" thay cho "Ranh 2: Cấp 4";
   - dòng tóm tắt các đoạn dưới bảng ("tim–1,5 m: Cấp 1 · 1,5–2,5 m: Cấp 4 · ...");
   - ghi tên cấp trong từng đoạn trên hình mặt cắt.
2. **Chưa thử trong AutoCAD**:
   - `BVM_CHEN`: lỗi "Can't find the Subassembly with this itemId" (cả trái lẫn phải). Đã sửa 2 lần (catalog dạng
     Category ở `%LOCALAPPDATA%\BuVenhMoRong\Catalog`, dự phòng tạo từ BasicLane rồi đổi bộ sinh hình). Chờ người dùng
     thử và gửi thông báo lỗi nếu còn.
   - Bảng cấp tự định nghĩa, đổi mã vật liệu, toàn bộ Chạy BIM.
   - Target cao độ `CaoDoMep` chưa có trong bài thử E2E (E2E chỉ thử `Ranh_01` bằng offset alignment).
3. Có thể làm: đọc cấp từ tên / layer của đường target
   (API có `WidthOffsetTarget.TargetId`).
4. `docs/mat-cat-mau.png` là ảnh cũ (trước bảng cấp), README / MO-TA còn dùng làm ảnh đầu trang - nên thay.

## Mang sang máy khác
- Repo git riêng ở thư mục này (không nằm trong repo TKDuong).
- Máy mới cần: .NET SDK 8+, Civil 3D 2025 hoặc 2026 (hoặc Object Enabler) để build; Python không cần.
- Chạy `.\build.ps1` để có bộ cài trong `dist\`; cài bằng `dist\BuVenhMoRong-1.0.0.zip` (xem `package/bo-cai/HUONG-DAN.txt`).
