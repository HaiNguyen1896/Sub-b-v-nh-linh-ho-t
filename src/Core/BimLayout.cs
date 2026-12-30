using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BuVenhMoRong.Core
{
    /// <summary>Một đoạn trên mặt cắt BIM: [X0, X1] dựng theo loại Kind (0 = làm mới / cạp, k = cấp k của bảng cấp).</summary>
    public readonly record struct BimSegment(double X0, double X1, int Kind);

    /// <summary>
    /// Chế độ "Chạy BIM": cấp bù vênh không tự chọn theo ΔH mà lấy theo các đường ranh đã duyệt.
    /// Mỗi ô ranh i có bề rộng X[i] (target hoặc số) và loại kết cấu Kind[i] của đoạn từ ranh trước tới ranh i;
    /// đoạn cuối, tới mép mặt đường, theo KindEdge. Thứ tự loại tùy ý.
    /// </summary>
    public sealed class BimLayout
    {
        public const int Slots = 10;
        public const int NewWork = 0;   // loại "làm mới / cạp mở rộng"

        public double[] X = new double[Slots];   // 0 = không dùng
        public int[] Kind = Enumerable.Repeat(1, Slots).ToArray();
        public int KindEdge = NewWork;

        /// <summary>Bề rộng các ranh theo số nhập (0 = không dùng).</summary>
        public double?[] Widths() => X.Select(x => x > 0 ? (double?)x : null).ToArray();

        public static BimLayout Default()
        {
            var b = new BimLayout();
            b.X[0] = 3.5;          // giống "Chạy mới": tim -> 3.5 m cấp 1, ra mép là cạp mở rộng
            return b;
        }

        public BimLayout Clone() => new() { X = (double[])X.Clone(), Kind = (int[])Kind.Clone(), KindEdge = KindEdge };

        public static string XParam(int i) => $"Ranh_{i + 1:00}_Rong";
        public static string KindParam(int i) => $"Ranh_{i + 1:00}_Loai";
        public static string TargetName(int i) => $"Ranh_{i + 1:00}";
        public const string KindEdgeParam = "Mep_Loai";

        /// <summary>Đường cũ tính tới hết đoạn bù vênh ngoài cùng (dùng cho mặt đất xem trước).</summary>
        public static double OldExtent(IEnumerable<BimSegment> segs) =>
            segs.Where(q => q.Kind != NewWork).Select(q => q.X1).DefaultIfEmpty(0).Max();

        public static string KindName(int kind, LevelingTable t) =>
            kind == NewWork ? "Làm mới (cạp)"
            : t != null && kind >= 1 && kind <= t.Tiers.Count
                ? (string.IsNullOrWhiteSpace(t.Tiers[kind - 1].Name) ? $"Cấp {kind}" : t.Tiers[kind - 1].Name)
                : $"Cấp {kind}";

        public string Validate(LevelingTable t)
        {
            int n = t?.Tiers.Count ?? 0;
            for (int i = 0; i < Slots; i++)
            {
                if (X[i] < 0) return $"Ranh {i + 1}: bề rộng phải ≥ 0";
                if (Kind[i] < 0) return $"Ranh {i + 1}: chưa chọn loại đoạn (cấp vừa bị xóa?)";
                if (Kind[i] > n) return $"Ranh {i + 1}: loại {Kind[i]} không có (0 = làm mới, 1–{n} = cấp)";
            }
            if (KindEdge < 0) return "Mép mặt đường: chưa chọn loại đoạn (cấp vừa bị xóa?)";
            if (KindEdge > n) return $"Mép mặt đường: loại {KindEdge} không có (0 = làm mới, 1–{n} = cấp)";
            return null;
        }

        /// <summary>
        /// Chia [0, wEdge] thành các đoạn. xs[i] = bề rộng thực của ranh i (null / ≤ 0 = không dùng).
        /// Ranh xếp theo bề rộng; đoạn kết thúc ở ranh nào lấy loại của ranh đó. Hai đoạn liền cùng loại được gộp.
        /// </summary>
        public List<BimSegment> Resolve(IReadOnlyList<double?> xs, double wEdge, List<string> warnings)
        {
            var marks = new List<(double X, int Kind, int Slot)>();
            for (int i = 0; i < Slots && i < xs.Count; i++)
            {
                if (xs[i] is not double x || x <= 1e-6) continue;
                if (x >= wEdge - 1e-6)
                {
                    warnings?.Add($"Ranh {i + 1} ({x.ToString("0.###", CultureInfo.InvariantCulture)} m) nằm ngoài mép mặt đường: bỏ qua");
                    continue;
                }
                marks.Add((x, Kind[i], i));
            }
            marks = marks.OrderBy(m => m.X).ThenBy(m => m.Slot).ToList();
            marks.Add((wEdge, KindEdge, Slots));

            var segs = new List<BimSegment>();
            double at = 0;
            foreach (var (x, k, _) in marks)
            {
                if (x - at < 1e-3) continue;       // ranh trùng nhau / sát nhau: đoạn rỗng
                if (segs.Count > 0 && segs[^1].Kind == k) segs[^1] = segs[^1] with { X1 = x };
                else segs.Add(new BimSegment(at, x, k));
                at = x;
            }
            if (segs.Count > 0) segs[^1] = segs[^1] with { X1 = wEdge };
            return segs;
        }
    }
}
