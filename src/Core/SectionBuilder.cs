using System;
using System.Collections.Generic;
using System.Linq;

namespace BuVenhMoRong.Core
{
    public sealed record ShapeOut(string Code, List<Pt> Points)
    {
        public double Area => Math.Abs(Region.SignedArea(Points));
    }

    public sealed class SectionResult
    {
        public readonly List<ShapeOut> Shapes = new();
        public readonly List<(string[] Codes, IReadOnlyList<Pt> Points)> Lines = new();
        public readonly List<(string Code, Pt Point)> Marks = new();
        public readonly List<string> Warnings = new();
        public double Area(string code) => Shapes.Where(s => s.Code == code).Sum(s => s.Area);
    }

    /// <summary>
    /// Dựng mặt cắt trong hệ cục bộ: x >= 0 hướng ra ngoài tính từ điểm gắn, y tính từ cao độ thiết kế.
    /// Không phụ thuộc API Autodesk nên kiểm thử được độc lập.
    /// </summary>
    public static class SectionBuilder
    {
        private const double Eps = 1e-6;

        /// <param name="eg">Mặt đường cũ + địa hình; null khi không có bề mặt.</param>
        public static SectionResult Build(SectionSpec s, Pwl eg)
        {
            var r = new SectionResult();
            double wNew = s.WNew, wOld = Math.Min(Math.Max(0, s.WOld), wNew);
            if (!Pavement(r, s, eg, out var top, out var bed)) return r;
            if (wOld > Eps && wOld < wNew - Eps) r.Marks.Add(("MepDuongCu", new Pt(wOld, top.Left(wOld))));

            Pwl datum = null;
            double yOldEdge = Math.Min(bed.Right(wOld), eg.Right(wOld));
            if (wOld > 0.01)
            {
                datum = BuildLeveling(r, s, bed, eg, wOld);
                yOldEdge = datum.Left(wOld);
            }
            if (wNew - wOld > 0.01)
            {
                var u = BuildWidening(r, s, top, bed, eg, wOld, wNew, yOldEdge, true, true);
                datum = datum == null ? u : datum.Then(u);
            }
            if (datum != null) r.Lines.Add((new[] { "Datum" }, datum.Points));
            return r;
        }

        /// <summary>
        /// Chạy BIM: mặt cắt chia sẵn thành các đoạn (cấp bù vênh / làm mới) theo ranh đã duyệt, không tự chọn cấp theo ΔH.
        /// s.WNew = bề rộng tới mép mặt đường, s.Slope = dốc từ tim tới cao độ mép.
        /// </summary>
        public static SectionResult BuildBim(SectionSpec s, IReadOnlyList<BimSegment> segs, Pwl eg)
        {
            var r = new SectionResult();
            if (!Pavement(r, s, eg, out var top, out var bed)) return r;
            var tiers = Leveling.Tiers(s);
            for (int i = 1; i < segs.Count; i++) r.Marks.Add(("RanhCap", new Pt(segs[i].X0, top.Left(segs[i].X0))));

            Pwl datum = null;
            for (int i = 0; i < segs.Count; i++)
            {
                var (xa, xb, kind) = segs[i];
                if (xb - xa < 1e-3) continue;
                Pwl u;
                if (kind == BimLayout.NewWork)
                {
                    double yIn = datum != null ? datum.Left(xa) : Math.Min(bed.Right(xa), eg.Right(xa));
                    bool afterOld = i > 0 && segs[i - 1].Kind != BimLayout.NewWork;
                    u = BuildWidening(r, s, top, bed, eg, xa, xb, yIn, afterOld, i == segs.Count - 1);
                }
                else if (kind >= 1 && kind <= tiers.Count)
                    u = BuildTier(r, s, tiers[kind - 1], bed, eg, xa, xb);
                else
                {
                    r.Warnings.Add($"Đoạn {xa:0.###}–{xb:0.###} m: không có cấp {kind}.");
                    continue;
                }
                datum = datum == null ? u : datum.Then(u);
            }
            if (datum != null) r.Lines.Add((new[] { "Datum" }, datum.Points));
            return r;
        }

        /// <summary>2 lớp thảm + điểm tim, mép. Trả về false khi bề mặt EG không đủ để dựng tiếp.</summary>
        private static bool Pavement(SectionResult r, SectionSpec s, Pwl eg, out Pwl top, out Pwl bed)
        {
            double wNew = s.WNew;
            top = new Pwl((0, 0), (wNew, wNew * s.Slope));
            var bottomMat = top.Offset(-s.HBtnMat);
            bed = bottomMat.Offset(-s.HBtnMong);        // đáy BTN móng = giới hạn trên của phần bù vênh
            Add(r, ShapeCodes.BtnMat, top, bottomMat, 0, wNew);
            Add(r, ShapeCodes.BtnMong, bottomMat, bed, 0, wNew);
            r.Lines.Add((new[] { "Top", "FG" }, top.Points));
            // Crown, ETW phải là 2 điểm đầu tiên ở mọi mặt cắt: Civil 3D nhớ điểm nối của subassembly lề / taluy theo số thứ tự.
            r.Marks.Add(("Crown", new Pt(0, 0)));
            r.Marks.Add(("ETW", new Pt(wNew, top.Left(wNew))));
            if (eg == null || eg.MinX > 1e-3 || eg.MaxX < wNew - 1e-3)
            {
                r.Warnings.Add("Bề mặt EG không phủ hết bề rộng mặt đường: chỉ dựng được 2 lớp thảm.");
                return false;
            }
            return true;
        }

        // ---- Vùng đường cũ: cào bóc + bù vênh theo cấp. Trả về mặt nền sau khi cào. ----
        private static Pwl BuildLeveling(SectionResult r, SectionSpec s, Pwl bed, Pwl eg, double wOld)
        {
            var g = eg.Slice(0, wOld);
            var b = bed.Slice(0, wOld);

            var mill = b;
            if (s.MillForMinThickness && s.HBtnMin > 0)
                mill = MillLine(b, g, s.HBtnMin);
            Add(r, ShapeCodes.CaoBoc, g, mill, 0, wOld);
            var ground = Pwl.Min(g, mill);

            // Mỗi điểm trên mặt cắt lấy cấp theo ΔH tại đó; ranh giới cấp là đường đứng tại nơi ΔH đúng bằng ngưỡng.
            var thickness = Pwl.Sub(b, ground);
            foreach (var tier in Leveling.Tiers(s))
                foreach (var (xa, xb) in Leveling.Band(thickness, tier.From, tier.To))
                    LayTier(r, tier, b, ground, xa, xb);
            return ground;
        }

        /// <summary>
        /// Chạy BIM, đoạn [xa, xb] dựng đúng cấp đã duyệt: lớp nguyên dày dưới thảm, rồi bù vênh xuống mặt cũ.
        /// Chỗ mặt cũ cao hơn đáy lớp nguyên dày thì cào bóc. Trả về mặt nền sau khi cào.
        /// </summary>
        private static Pwl BuildTier(SectionResult r, SectionSpec s, LevelingTier tier, Pwl bed, Pwl eg, double xa, double xb)
        {
            var g = eg.Slice(xa, xb);
            var b = bed.Slice(xa, xb);
            double t = tier.Layers.Where(l => l.H > Region.MinThickness).Sum(l => l.H);
            var floor = b.Offset(-t);
            var mill = tier.No == 1 && s.MillForMinThickness && s.HBtnMin > 0 ? MillLine(floor, g, s.HBtnMin) : floor;
            Add(r, ShapeCodes.CaoBoc, g, mill, xa, xb);
            var ground = Pwl.Min(g, mill);
            LayTier(r, tier, b, ground, xa, xb);
            return ground;
        }

        /// <summary>Các lớp nguyên dày của cấp (từ đáy thảm b xuống), rồi lớp bù vênh tới mặt nền ground.</summary>
        private static void LayTier(SectionResult r, LevelingTier tier, Pwl b, Pwl ground, double xa, double xb)
        {
            double t = 0;
            foreach (var (code, _, h) in tier.Layers)
            {
                if (h <= Region.MinThickness) continue;
                Add(r, code, b.Offset(-t), b.Offset(-t - h), xa, xb);
                t += h;
            }
            Add(r, tier.BvCode, b.Offset(-t), ground, xa, xb);
        }

        /// <summary>Đáy cào: tại nơi 0 &lt; bù vênh &lt; min thì hạ xuống đủ chiều dày min; còn lại là đáy lớp thảm.</summary>
        private static Pwl MillLine(Pwl bed, Pwl g, double min)
        {
            var d = Pwl.Sub(bed, g);
            var pts = new List<Pt>();
            var zero = new Pwl((d.MinX, 0), (d.MaxX, 0));
            var lim = new Pwl((d.MinX, min), (d.MaxX, min));
            var xs = Pwl.Cells(d, zero, d.MinX, d.MaxX).SelectMany(c => new[] { c.X0, c.X1 })
                .Concat(Pwl.Cells(d, lim, d.MinX, d.MaxX).SelectMany(c => new[] { c.X0, c.X1 }))
                .OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double x0 = xs[i], x1 = xs[i + 1];
                if (x1 - x0 < 1e-9) continue;
                double mid = (d.Right(x0) + d.Left(x1)) / 2;
                double drop = mid > 0 && mid < min ? min : 0;
                pts.Add(new Pt(x0, bed.Right(x0) - drop));
                pts.Add(new Pt(x1, bed.Left(x1) - drop));
            }
            return new Pwl(pts);
        }

        // ---- Vùng cạp / làm mới [wOld, wNew]: kết cấu mới, đắp / đào nền, đánh cấp; đoạn ngoài cùng (last) có thêm lề + taluy
        // khi bật s.Verge, không thì dừng thẳng đứng ở mép mặt đường.
        // batter: có mái vát khuôn tựa vào đường cũ ở mép trong. Trả về mặt nền thi công (tới chân taluy nếu có). ----
        private static Pwl BuildWidening(SectionResult r, SectionSpec s, Pwl top, Pwl bed, Pwl eg,
            double wOld, double wNew, double yOldEdge, bool batter, bool last)
        {
            var b = bed.Slice(wOld, wNew);
            var layers = new[] { (ShapeCodes.CpddL1, s.HL1), (ShapeCodes.CpddL2, s.HL2), (ShapeCodes.K98, s.HK98) };
            double total = layers.Sum(l => l.Item2);

            // Mái vát khuôn tại mép đường cũ (nếu có) chặn mép trong của các lớp.
            Func<Pwl, Pwl> clip = y => y;
            if (batter && s.BoxBatter > 1e-6)
            {
                double drop = Math.Max(0, yOldEdge - Math.Min(b.Right(wOld), b.Left(wNew)) + total) + 1;
                double xEnd = wOld + s.BoxBatter * drop;
                var bat = new Pwl((wOld, yOldEdge), (xEnd, yOldEdge - drop), (Math.Max(xEnd, wNew) + 1, yOldEdge - drop));
                clip = y => Pwl.Max(y, bat);
            }

            double t = 0;
            var upper = b;
            foreach (var (code, h) in layers)
            {
                if (h <= 0) continue;
                t += h;
                var lower = clip(b.Offset(-t));
                Add(r, code, upper, lower, wOld, wNew);
                upper = lower;
            }
            r.Lines.Add((new[] { "DayKhuon" }, upper.Points));

            var u = upper;
            if (last && s.Verge)
            {
                // Lề + taluy
                double yEdge = top.Left(wNew);
                double xh = wNew + s.ShoulderWidth, yh = yEdge + s.ShoulderWidth * s.ShoulderSlope;
                var outer = new List<Pt> { new Pt(wNew, yEdge) };
                if (s.ShoulderWidth > Eps)
                {
                    outer.Add(new Pt(xh, yh));
                    r.Marks.Add(("Le", new Pt(xh, yh)));
                    r.Lines.Add((new[] { "LeDat", "FG" }, outer.ToList()));
                }

                if (xh > eg.MaxX + Eps)
                {
                    r.Warnings.Add("Bề mặt EG không phủ tới mép lề: không dựng được taluy.");
                    return upper;
                }
                bool fill = yh > eg.Left(xh);
                var toe = Daylight(eg, xh, yh, fill ? -1 / s.FillRun : 1 / s.CutRun);
                if (toe == null)
                {
                    r.Warnings.Add("Taluy không gặp bề mặt EG trong phạm vi dò: tăng SearchWidth hoặc mở rộng bề mặt.");
                    return upper;
                }
                if (toe.Value.X - xh > Eps)
                {
                    outer.Add(toe.Value);
                    r.Lines.Add((new[] { fill ? "TaluyDap" : "TaluyDao", "FG" }, new[] { new Pt(xh, yh), toe.Value }));
                }
                r.Marks.Add(("Daylight", toe.Value));
                if (outer.Count > 1) u = upper.Then(new Pwl(outer));
            }

            double xEndAll = u.MaxX;
            var gnd = eg.Slice(wOld, xEndAll);
            Add(r, ShapeCodes.DaoNen, gnd, u, wOld, xEndAll);

            var benched = Bench(s, u, gnd);
            Add(r, ShapeCodes.DanhCap, gnd, benched, wOld, xEndAll);
            Add(r, ShapeCodes.DapK95, u, benched, wOld, xEndAll);
            return u;
        }

        /// <summary>Giao điểm đầu tiên của tia (xh, yh, độ dốc k) với bề mặt, đi ra ngoài.</summary>
        internal static Pt? Daylight(Pwl eg, double xh, double yh, double k)
        {
            if (Math.Abs(yh - eg.Left(xh)) < 1e-4) return new Pt(xh, yh);
            if (eg.MaxX - xh < Eps) return null;
            var ray = new Pwl((xh, yh), (eg.MaxX, yh + k * (eg.MaxX - xh)));
            double sign = 0;
            foreach (var c in Pwl.Cells(ray, eg, xh, eg.MaxX))
            {
                double mid = (c.A0 + c.A1 - c.B0 - c.B1) / 2;
                if (sign == 0) sign = Math.Sign(mid);
                else if (mid * sign < 0) return new Pt(c.X0, c.A0);
                if (Math.Abs(c.A1 - c.B1) < 1e-9) return new Pt(c.X1, c.A1);
            }
            return null;
        }

        /// <summary>
        /// Mặt đất sau đánh cấp: trong mỗi đoạn đắp, đi từ chân taluy ngược vào trong, mỗi bậc nằm ngang
        /// bắt đầu từ mặt đất và ăn sâu vào mái cũ. Chỗ dốc nhỏ hơn BenchMinSlope giữ nguyên mặt đất.
        /// </summary>
        private static Pwl Bench(SectionSpec s, Pwl u, Pwl g)
        {
            if (s.BenchWidth <= 0.05) return g;
            var ranges = new List<(double A, double B)>();
            foreach (var c in Pwl.Cells(u, g, g.MinX, g.MaxX))
            {
                if ((c.A0 - c.B0 + c.A1 - c.B1) / 2 <= Region.MinThickness) continue;
                if (ranges.Count > 0 && c.X0 - ranges[^1].B < 1e-9) ranges[^1] = (ranges[^1].A, c.X1);
                else ranges.Add((c.X0, c.X1));
            }

            var steps = new List<(double A, double B, double Y)>();
            foreach (var (a, e) in ranges)
            {
                double x = e;
                while (x - a > 0.01)
                {
                    double y = g.Left(x), xn = Math.Max(a, x - s.BenchWidth);
                    if (s.BenchHeight > 0.05)
                    {
                        // điểm gần nhất phía trong mà mặt đất cao hơn bậc đúng BenchHeight
                        var hit = g.Slice(xn, x).RangesAtLeast(y + s.BenchHeight);
                        if (hit.Count > 0) xn = Math.Clamp(hit[^1].B, xn, x - 0.05);
                    }
                    if ((g.Right(xn) - y) / (x - xn) >= s.BenchMinSlope) steps.Add((xn, x, y));
                    x = xn;
                }
            }
            if (steps.Count == 0) return g;

            var pts = new List<Pt>();
            double at = g.MinX;
            foreach (var (a, e, y) in steps.OrderBy(q => q.A))
            {
                if (a - at > 1e-9) pts.AddRange(g.Slice(at, a).Points);
                pts.AddRange(Pwl.Min(g.Slice(a, e), new Pwl((a, y), (e, y))).Points);
                at = e;
            }
            if (g.MaxX - at > 1e-9) pts.AddRange(g.Slice(at, g.MaxX).Points);
            return new Pwl(pts);
        }

        private static void Add(SectionResult r, string code, Pwl up, Pwl lo, double xa, double xb)
        {
            foreach (var poly in Region.Between(up, lo, xa, xb)) r.Shapes.Add(new ShapeOut(code, poly));
        }
    }

    /// <summary>Điểm / link / shape đã gộp trùng, sẵn sàng đưa vào CorridorState.</summary>
    public sealed class SectionGraph
    {
        public sealed class Node { public Pt P; public readonly SortedSet<string> Codes = new(StringComparer.Ordinal); }
        public sealed class Edge { public int A, B; public readonly SortedSet<string> Codes = new(StringComparer.Ordinal); }

        public readonly List<Node> Nodes = new();
        public readonly List<Edge> Edges = new();
        public readonly List<(string Code, int[] Edges)> Shapes = new();

        private readonly Dictionary<(long, long), int> _nodeIx = new();
        private readonly Dictionary<(int, int), int> _edgeIx = new();

        public SectionGraph(SectionResult r)
        {
            foreach (var (code, p) in r.Marks) Nodes[NodeAt(p)].Codes.Add(code);
            foreach (var (codes, pts) in r.Lines)
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    int e = EdgeOf(NodeAt(pts[i]), NodeAt(pts[i + 1]));
                    if (e >= 0) Edges[e].Codes.UnionWith(codes);
                }
            foreach (var s in r.Shapes)
            {
                var n = s.Points.Select(NodeAt).ToList();
                var es = new List<(int E, bool Forward)>();
                for (int i = 0; i < n.Count; i++)
                {
                    int a = n[i], e = EdgeOf(a, n[(i + 1) % n.Count]);
                    if (e >= 0) es.Add((e, Edges[e].A == a));
                }
                if (es.Count >= 3) Shapes.Add((s.Code, StartForward(es)));
            }
        }

        /// <summary>
        /// Civil 3D nối đỉnh shape theo chiều lưu của link đầu tiên. Cạnh dùng chung với lớp vẽ trước có thể ngược
        /// chiều đi vòng, đứng đầu thì shape bị xoắn: xoay danh sách để bắt đầu từ cạnh thuận chiều.
        /// Mọi cạnh đều ngược thì đi vòng theo chiều kia.
        /// </summary>
        private static int[] StartForward(List<(int E, bool Forward)> es)
        {
            int k = es.FindIndex(q => q.Forward);
            var ids = es.Select(q => q.E);
            return (k < 0 ? ids.Reverse() : ids.Skip(k).Concat(ids.Take(k))).ToArray();
        }

        private int NodeAt(Pt p)
        {
            long kx = (long)Math.Round(p.X * 1e4), ky = (long)Math.Round(p.Y * 1e4);
            for (long i = -1; i <= 1; i++)
                for (long j = -1; j <= 1; j++)
                    if (_nodeIx.TryGetValue((kx + i, ky + j), out int hit)
                        && Math.Abs(Nodes[hit].P.X - p.X) < 5e-5 && Math.Abs(Nodes[hit].P.Y - p.Y) < 5e-5) return hit;
            Nodes.Add(new Node { P = p });
            _nodeIx[(kx, ky)] = Nodes.Count - 1;
            return Nodes.Count - 1;
        }

        private int EdgeOf(int a, int b)
        {
            if (a == b) return -1;
            var key = a < b ? (a, b) : (b, a);
            if (_edgeIx.TryGetValue(key, out int e)) return e;
            Edges.Add(new Edge { A = a, B = b });
            return _edgeIx[key] = Edges.Count - 1;
        }
    }
}
