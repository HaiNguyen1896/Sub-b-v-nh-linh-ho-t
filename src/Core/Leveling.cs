using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BuVenhMoRong.Core
{
    public sealed class LevelMaterial
    {
        /// <summary>Mã ghép vào shape code: {Code}_TangCuong, {Code}_BuVenh. Chỉ chữ không dấu, số, gạch dưới.</summary>
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class LevelLayer
    {
        /// <summary>Mã vật liệu.</summary>
        public string M { get; set; } = "";
        public double H { get; set; }
    }

    public sealed class LevelTierDef
    {
        public string Name { get; set; } = "";
        /// <summary>Lớp nguyên dày, từ trên xuống, ngay dưới 2 lớp thảm.</summary>
        public List<LevelLayer> Layers { get; set; } = new();
        /// <summary>Mã vật liệu bù vênh, nằm dưới các lớp nguyên dày tới mặt đường cũ.</summary>
        public string Bv { get; set; } = "";
    }

    /// <summary>
    /// Bảng cấp bù vênh do người dùng định nghĩa, lưu thành chuỗi JSON trong một tham số của subassembly.
    /// Ngưỡng ΔH của một cấp = tổng chiều dày các lớp nguyên dày; cấp đó áp dụng tới ngưỡng của cấp kế tiếp.
    /// </summary>
    public sealed class LevelingTable
    {
        private static readonly Regex CodeRx = new("^[A-Za-z][A-Za-z0-9_]*$");

        public List<LevelMaterial> Materials { get; set; } = new();
        public List<LevelTierDef> Tiers { get; set; } = new();

        /// <summary>KCTC loại 2: bù vênh BTN → HHBR + BV HHBR → HHBR + CPĐD L1 + BV L1 → HHBR + CPĐD L2 + BV L2.</summary>
        public static LevelingTable Default() => new()
        {
            Materials =
            {
                new() { Code = "BTN", Name = "BTN" }, new() { Code = "HHBR", Name = "HHBR" },
                new() { Code = "CPDD_L1", Name = "CPĐD loại 1" }, new() { Code = "CPDD_L2", Name = "CPĐD loại 2" },
            },
            Tiers =
            {
                new() { Name = "Cấp 1", Bv = "BTN" },
                new() { Name = "Cấp 2", Bv = "HHBR", Layers = { new() { M = "HHBR", H = 0.10 } } },
                new() { Name = "Cấp 3", Bv = "CPDD_L1", Layers = { new() { M = "HHBR", H = 0.10 }, new() { M = "CPDD_L1", H = 0.15 } } },
                new() { Name = "Cấp 4", Bv = "CPDD_L2", Layers = { new() { M = "HHBR", H = 0.10 }, new() { M = "CPDD_L2", H = 0.27 } } },
            },
        };

        public string ToJson() => JsonSerializer.Serialize(this);   // mặc định thoát ký tự ngoài ASCII

        /// <summary>Chuỗi rỗng = bảng mặc định; JSON hỏng thì ném lỗi.</summary>
        public static LevelingTable FromJson(string json) =>
            string.IsNullOrWhiteSpace(json) ? Default() : JsonSerializer.Deserialize<LevelingTable>(json) ?? Default();

        public LevelingTable Clone() => FromJson(ToJson());

        public static double Start(LevelTierDef t) => t.Layers.Sum(l => l.H);

        public string NameOf(string code) => Materials.FirstOrDefault(m => m.Code == code)?.Name is { Length: > 0 } n ? n : code;

        /// <summary>Lỗi của bảng; null = hợp lệ.</summary>
        public string Validate()
        {
            var e = new List<string>();
            if (Tiers.Count == 0) e.Add("Bảng cấp bù vênh phải có ít nhất 1 cấp");
            var codes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in Materials)
            {
                if (!CodeRx.IsMatch(m.Code ?? "")) e.Add($"Mã vật liệu '{m.Code}' chỉ được gồm chữ không dấu, số, gạch dưới, bắt đầu bằng chữ");
                else if (!codes.Add(m.Code)) e.Add($"Mã vật liệu '{m.Code}' bị trùng");
            }
            for (int i = 0; i < Tiers.Count; i++)
            {
                var t = Tiers[i];
                string n = string.IsNullOrWhiteSpace(t.Name) ? $"Cấp {i + 1}" : t.Name;
                if (!codes.Contains(t.Bv ?? "")) e.Add($"{n}: vật liệu bù vênh '{t.Bv}' chưa có trong danh sách vật liệu");
                foreach (var l in t.Layers)
                {
                    if (!codes.Contains(l.M ?? "")) e.Add($"{n}: vật liệu '{l.M}' chưa có trong danh sách vật liệu");
                    if (!(l.H > 0)) e.Add($"{n}: chiều dày lớp {l.M} phải lớn hơn 0");
                }
                if (i == 0 && Start(t) > 1e-9) e.Add($"{n}: cấp đầu tiên không được có lớp nguyên dày (phải bắt đầu từ ΔH = 0)");
                if (i > 0 && Start(t) <= Start(Tiers[i - 1]) + 1e-6)
                    e.Add($"{n}: tổng chiều dày lớp nguyên dày ({Start(t) * 100:0.#} cm) phải lớn hơn của cấp trước ({Start(Tiers[i - 1]) * 100:0.#} cm)");
            }
            return e.Count == 0 ? null : string.Join("; ", e);
        }

        /// <summary>Lớp nguyên dày dạng chữ: "HHBR 0.10 + CPDD_L1 0.15".</summary>
        public static string FormatLayers(IEnumerable<LevelLayer> layers) =>
            string.Join(" + ", layers.Select(l => l.M + " " + l.H.ToString("0.###", CultureInfo.InvariantCulture)));

        public static bool TryParseLayers(string text, out List<LevelLayer> layers, out string error)
        {
            layers = new List<LevelLayer>(); error = null;
            foreach (var part in (text ?? "").Split('+').Select(p => p.Trim()).Where(p => p != ""))
            {
                var bits = part.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (bits.Length != 2 || !Num.TryParse(bits[1], out double h))
                {
                    error = $"'{part}' phải có dạng MÃ CHIỀU_DÀY, ví dụ HHBR 0.10";
                    return false;
                }
                layers.Add(new LevelLayer { M = bits[0], H = h });
            }
            return true;
        }
    }

    /// <summary>Một cấp đã tính ngưỡng. Áp dụng khi From ≤ ΔH &lt; To.</summary>
    public sealed record LevelingTier(int No, string Name, (string Code, string Name, double H)[] Layers,
        string BvCode, string BvName, double From, double To);

    public static class Leveling
    {
        public static IReadOnlyList<LevelingTier> Tiers(SectionSpec s)
        {
            var tb = s.Levels ?? LevelingTable.Default();
            var r = new List<LevelingTier>();
            for (int i = 0; i < tb.Tiers.Count; i++)
            {
                var t = tb.Tiers[i];
                double from = LevelingTable.Start(t);
                double to = i + 1 < tb.Tiers.Count ? LevelingTable.Start(tb.Tiers[i + 1]) : double.PositiveInfinity;
                r.Add(new LevelingTier(i + 1, string.IsNullOrWhiteSpace(t.Name) ? $"Cấp {i + 1}" : t.Name,
                    t.Layers.Select(l => (ShapeCodes.Full(l.M), tb.NameOf(l.M), l.H)).ToArray(),
                    ShapeCodes.Bv(t.Bv), "BV " + tb.NameOf(t.Bv), from, to));
            }
            return r;
        }

        /// <summary>
        /// ΔH dạng nêm trên bề rộng w, đi qua mọi cấp với bề rộng mỗi cấp bằng nhau: dùng cho hình minh họa
        /// và mặt đường cũ giả định khi xem subassembly trong Assembly.
        /// </summary>
        public static Pwl Wedge(SectionSpec s, double w, out double[] marksX)
        {
            var tiers = Tiers(s);
            int n = Math.Max(1, tiers.Count);
            double last = tiers.Count > 0 ? tiers[^1].From : 0;
            double prev = tiers.Count > 1 ? tiers[^2].From : 0;
            double first = tiers.Count > 1 ? tiers[1].From : 0.1;
            var pts = new List<Pt> { new(0, -Math.Max(0.03, 0.3 * Math.Max(first, 0.05))) };
            double x0 = 0.10 * w, span = 0.9 * w / n;
            marksX = new double[tiers.Count];
            for (int i = 0; i < tiers.Count; i++)
            {
                marksX[i] = x0 + i * span;
                pts.Add(new Pt(marksX[i], tiers[i].From));
            }
            pts.Add(new Pt(w, last + Math.Max(0.10, 0.5 * (last - prev))));
            return new Pwl(pts);
        }

        /// <summary>
        /// Mặt đường cũ + địa hình giả định (hệ cục bộ một bên): đường cũ dạng nêm qua mọi cấp, ngoài mép cũ là mái
        /// đắp cũ dốc xuống, để thấy mọi loại vật liệu khi xem subassembly trong Assembly.
        /// </summary>
        public static Pwl PreviewGround(SectionSpec s)
        {
            double bed = -s.HBtnMat - s.HBtnMong, w = Math.Max(s.WOld, 0.1);
            var dh = Wedge(s, w, out _);
            var pts = dh.Points.Select(p => new Pt(p.X, bed + p.X * s.Slope - p.Y)).ToList();
            double yEdge = pts[^1].Y;
            pts.Add(new Pt(w + 4.5, yEdge - 3));
            pts.Add(new Pt(Math.Max(s.WNew, w) + s.ShoulderWidth + 60, yEdge - 3.5));
            return new Pwl(pts);
        }

        /// <summary>Các khoảng x mà lo ≤ d(x) &lt; hi (bỏ chỗ d gần như bằng 0).</summary>
        internal static List<(double A, double B)> Band(Pwl d, double lo, double hi)
        {
            var xs = d.Points.Select(p => p.X).ToList();
            foreach (double level in new[] { lo, hi }.Where(v => !double.IsInfinity(v)))
                foreach (var c in Pwl.Cells(d, new Pwl((d.MinX, level), (d.MaxX, level)), d.MinX, d.MaxX))
                { xs.Add(c.X0); xs.Add(c.X1); }
            xs.Sort();
            var r = new List<(double A, double B)>();
            double floor = Math.Max(lo, Region.MinThickness);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double a = xs[i], b = xs[i + 1];
                if (b - a < 1e-9) continue;
                double m = (d.Right(a) + d.Left(b)) / 2;
                if (m < floor - 1e-9 || m >= hi - 1e-9) continue;
                if (r.Count > 0 && Math.Abs(r[^1].B - a) < 1e-9) r[^1] = (r[^1].A, b);
                else r.Add((a, b));
            }
            return r;
        }
    }
}
