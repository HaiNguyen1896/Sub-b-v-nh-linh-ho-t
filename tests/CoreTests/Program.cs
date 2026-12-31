using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BuVenhMoRong.Core;

// Bộ kiểm thử tối giản, không cần NuGet:  dotnet run --project tests/CoreTests
int fail = 0, pass = 0;
void Near(string what, double got, double want, double tol = 1e-6)
{
    if (Math.Abs(got - want) <= tol) pass++;
    else { fail++; Console.WriteLine($"SAI  {what}: được {got:0.######}, cần {want:0.######}"); }
}
void True(string what, bool ok) { if (ok) pass++; else { fail++; Console.WriteLine("SAI  " + what); } }

// Các bài thử dưới đây giữ BTN mặt 5 cm (bed = -0.12) để số liệu đối chiếu đơn giản
SectionSpec Flat() => new() { Slope = 0, WOld = 4, WNew = 4, HBtnMat = .05, Verge = true };
Pwl EgDepth(params (double x, double d)[] p) => new(p.Select(q => new Pt(q.x, -0.12 - q.d)));  // d = chiều dày bù vênh, bed = -0.12
string[] LevelCodes = { "BTN_BuVenh", "HHBR_TangCuong", "HHBR_BuVenh", "CPDD_L1_TangCuong", "CPDD_L1_BuVenh", "CPDD_L2_TangCuong", "CPDD_L2_BuVenh" };
void Areas(string what, SectionResult res, params (string Code, double A)[] want)
{
    foreach (var c in LevelCodes) Near($"{what}: {c}", res.Area(c), want.Where(w => w.Code == c).Sum(w => w.A));
}

// 1. Hai lớp thảm; bù mỏng (cấp 1) chỉ BTN
var r = SectionBuilder.Build(Flat(), EgDepth((0, .05), (40, .05)));
Near("BTN mặt", r.Area("BTN_Mat"), 4 * .05); Near("BTN móng", r.Area("BTN_Mong"), 4 * .07);
Areas("cấp 1", r, ("BTN_BuVenh", 4 * .05));

// 2. Cào bóc đều
r = SectionBuilder.Build(Flat(), EgDepth((0, -.04), (40, -.04)));
Near("cào bóc", r.Area("CaoBoc"), 4 * .04); Areas("cào: không bù", r);

// 3. Cắt nhau trong nhịp: dH -0.1 -> +0.1, giao đúng tại x=2 (BV BTN tới 10 cm vẫn là cấp 1)
r = SectionBuilder.Build(Flat(), EgDepth((0, -.1), (4, .1), (40, .1)));
Near("tam giác cào", r.Area("CaoBoc"), .1); Near("tam giác bù", r.Area("BTN_BuVenh"), .1);
True("2 tam giác", r.Shapes.Where(s => s.Code is "CaoBoc" or "BTN_BuVenh").All(s => s.Points.Count == 3));

// 4. Cấp 2: dH 0.20 -> HHBR 10 + BV HHBR 10
r = SectionBuilder.Build(Flat(), EgDepth((0, .2), (40, .2)));
Areas("cấp 2", r, ("HHBR_TangCuong", 4 * .1), ("HHBR_BuVenh", 4 * .1));

// 5. Cấp 3: dH 0.30 -> HHBR 10 + CPĐD L1 15 + BV L1 5
r = SectionBuilder.Build(Flat(), EgDepth((0, .3), (40, .3)));
Areas("cấp 3", r, ("HHBR_TangCuong", 4 * .1), ("CPDD_L1_TangCuong", 4 * .15), ("CPDD_L1_BuVenh", 4 * .05));

// 5b. Cấp 4: dH 0.40 -> HHBR 10 + CPĐD L2 27 + BV L2 3
r = SectionBuilder.Build(Flat(), EgDepth((0, .4), (40, .4)));
Areas("cấp 4", r, ("HHBR_TangCuong", 4 * .1), ("CPDD_L2_TangCuong", 4 * .27), ("CPDD_L2_BuVenh", 4 * .03));

// 6. Nêm dH = 0.1x trên 4 m: ranh giới cấp tại x = 1 / 2.5 / 3.7
r = SectionBuilder.Build(Flat(), EgDepth((0, 0), (4, .4), (40, .4)));
Areas("nêm", r, ("BTN_BuVenh", .05), ("HHBR_TangCuong", .1 * 3), ("HHBR_BuVenh", .1125),
    ("CPDD_L1_TangCuong", .15 * 1.2), ("CPDD_L1_BuVenh", .072), ("CPDD_L2_TangCuong", .27 * .3), ("CPDD_L2_BuVenh", .0045));
foreach (var c in new[] { "BTN_BuVenh", "HHBR_BuVenh", "CPDD_L1_TangCuong", "CPDD_L1_BuVenh", "CPDD_L2_TangCuong", "CPDD_L2_BuVenh" })
    True($"nêm: {c} 1 mảnh", r.Shapes.Count(s => s.Code == c) == 1);
True("nêm: HHBR 3 mảnh (cấp 2, 3, 4)", r.Shapes.Count(s => s.Code == "HHBR_TangCuong") == 3);
var bv1 = r.Shapes.First(s => s.Code == "BTN_BuVenh");
Near("nêm: BV BTN dừng tại x = 1", bv1.Points.Max(p => p.X), 1);

// 6b. Bảng cấp tự định nghĩa
// Bỏ cấp 2 (không bù vênh HHBR): BV BTN kéo tới 25 cm
var sp = Flat(); sp.Levels.Tiers.RemoveAt(1);
r = SectionBuilder.Build(sp, EgDepth((0, .2), (40, .2)));
Areas("bỏ BV HHBR", r, ("BTN_BuVenh", 4 * .2));
// Bỏ cấp 3, 4 (không dùng CPĐD): BV HHBR không giới hạn
sp = Flat(); sp.Levels.Tiers.RemoveRange(2, 2);
r = SectionBuilder.Build(sp, EgDepth((0, .4), (40, .4)));
Areas("bỏ CPĐD", r, ("HHBR_TangCuong", 4 * .1), ("HHBR_BuVenh", 4 * .3));
// Vật liệu mới, 2 cấp: BV BTNC19 tới 8 cm, rồi CPĐD L1 8 cm + BV CPĐD L1
sp = Flat();
sp.Levels = new LevelingTable
{
    Materials = { new() { Code = "BTNC19", Name = "BTNC 19" }, new() { Code = "CPDD_L1", Name = "CPĐD loại 1" } },
    Tiers = { new() { Bv = "BTNC19" }, new() { Bv = "CPDD_L1", Layers = { new() { M = "CPDD_L1", H = .08 } } } },
};
r = SectionBuilder.Build(sp, EgDepth((0, .05), (2, .05), (2, .2), (40, .2)));
Near("BV BTNC19", r.Area("BTNC19_BuVenh"), 2 * .05); Near("CPĐD L1 nguyên", r.Area("CPDD_L1_TangCuong"), 2 * .08);
Near("BV CPĐD L1", r.Area("CPDD_L1_BuVenh"), 2 * .12);
True("mã shape theo bảng", ShapeCodes.All(sp).Contains("BTNC19_BuVenh") && !ShapeCodes.All(sp).Contains("HHBR_BuVenh"));
// Lưu / đọc JSON giữ nguyên tên tiếng Việt
var back = LevelingTable.FromJson(sp.Levels.ToJson());
True("JSON khứ hồi", back.ToJson() == sp.Levels.ToJson() && back.NameOf("CPDD_L1") == "CPĐD loại 1" && sp.Levels.ToJson().All(c => c < 128));
True("chuỗi rỗng = mặc định", LevelingTable.FromJson("").Tiers.Count == 4);
// Lỗi bảng
LevelingTable Bad(Action<LevelingTable> f) { var t = LevelingTable.Default(); f(t); return t; }
True("ngưỡng không tăng báo lỗi", Bad(t => t.Tiers[3].Layers[1].H = .10).Validate() != null);
True("cấp đầu có lớp báo lỗi", Bad(t => t.Tiers[0].Layers.Add(new() { M = "HHBR", H = .05 })).Validate() != null);
True("vật liệu lạ báo lỗi", Bad(t => t.Tiers[1].Bv = "XYZ").Validate() != null);
True("mã có dấu báo lỗi", Bad(t => t.Materials[0].Code = "BTN mặt").Validate() != null);
True("bảng mặc định hợp lệ", LevelingTable.Default().Validate() == null);
True("đọc lớp", LevelingTable.TryParseLayers("HHBR 0,10 + CPDD_L1 0.15", out var ly, out _) && ly.Count == 2 && Math.Abs(ly[0].H - .1) < 1e-12);
True("lớp sai cú pháp", !LevelingTable.TryParseLayers("HHBR", out _, out _));
var cl = new SectionSpec(); var cl2 = cl.Clone(); cl2.Levels.Tiers.Clear();
True("Clone sao chép sâu bảng cấp", cl.Levels.Tiers.Count == 4);

// 7. Cào tạo nhám cho đủ min 3 cm
sp = Flat(); sp.MillForMinThickness = true;
r = SectionBuilder.Build(sp, EgDepth((0, .01), (40, .01)));
Near("cào thêm 2cm", r.Area("CaoBoc"), 4 * .02); Near("BTN đủ 3cm", r.Area("BTN_BuVenh"), 4 * .03);

// 8. Cạp trên nền đào phẳng (EG = +0.5): kết cấu + đào
sp = new SectionSpec { Slope = 0, WOld = 3.5, WNew = 5.5, HBtnMat = .05, Verge = true };
r = SectionBuilder.Build(sp, new Pwl((0, -.12), (3.5, -.12), (3.5, .5), (40, .5)));
Near("CPĐD L1", r.Area("CPDD_L1_CapMoRong"), 2 * .18); Near("CPĐD L2", r.Area("CPDD_L2_CapMoRong"), 2 * .30); Near("K98", r.Area("K98_CapMoRong"), 2 * .30);
Near("đào = hộp + mái 1:1", r.Area("DaoNen"), 2 * (.5 + .12 + .78) + .5 * .5 / 2); Near("đào: không đắp", r.Area("DapNen_K95"), 0);

// 9. Nền đắp trên mái 1:1.5 của đường cũ; đánh cấp 1 m
sp = new SectionSpec { Slope = 0, WOld = 3.5, WNew = 5.5, HBtnMat = .05, Verge = true };
var egFill = new Pwl((0, -.12), (3.5, -.12), (3.5 + 4.5, -3.12), (40, -3.12));
r = SectionBuilder.Build(sp, egFill);
var noBench = sp.Clone(); noBench.BenchWidth = 0; var r0 = SectionBuilder.Build(noBench, egFill);
True("có đánh cấp", r.Area("DanhCap") > .5); Near("không đánh cấp khi W=0", r0.Area("DanhCap"), 0);
Near("đắp = đắp gốc + đánh cấp", r.Area("DapNen_K95"), r0.Area("DapNen_K95") + r.Area("DanhCap"), 1e-4);
// Kiểm bằng cân bằng diện tích: (đắp + kết cấu + thảm vùng cạp) - đào = vùng giữa mặt hoàn thiện và EG
double design = 0; for (double x = 3.5 + 5e-5; x < 10.18; x += 1e-4) design += 1e-4 * (Math.Max(egFill.Left(x), x < 5.5 ? 0 : -(x - 5.5) / 1.5) - egFill.Left(x));
Near("cân bằng đào đắp", r0.Area("DapNen_K95") + r0.Area("CPDD_L1_CapMoRong") + r0.Area("CPDD_L2_CapMoRong") + r0.Area("K98_CapMoRong") + 2 * .12 - r0.Area("DaoNen"), design, 1e-3);
foreach (var b in r.Shapes.Where(s => s.Code == "DanhCap"))
    True("bậc rộng <= 1 m", b.Points.Max(p => p.X) - b.Points.Min(p => p.X) <= 1 + 1e-6);

// 10. Giới hạn chiều cao bậc
sp.BenchHeight = .4; r = SectionBuilder.Build(sp, egFill);
foreach (var b in r.Shapes.Where(s => s.Code == "DanhCap"))
    True("bậc cao <= 0.4 m", b.Points.Max(p => p.Y) - b.Points.Min(p => p.Y) <= .4 + 1e-6);

// 11. Vát khuôn 1:1 phía đường cũ, vẫn khớp khối lượng hộp trừ nêm
sp = new SectionSpec { Slope = 0, WOld = 3.5, WNew = 5.5, BoxBatter = 1, HBtnMat = .05, Verge = true };
r = SectionBuilder.Build(sp, new Pwl((0, -.12), (40, -.12)));
Near("kết cấu vát", r.Area("CPDD_L1_CapMoRong") + r.Area("CPDD_L2_CapMoRong") + r.Area("K98_CapMoRong"), 2 * .78 - .78 * .78 / 2);

// 12. EG thiếu / taluy không bắt được
True("EG null có cảnh báo", SectionBuilder.Build(Flat(), null).Warnings.Count == 1);
True("EG ngắn có cảnh báo", SectionBuilder.Build(new SectionSpec(), new Pwl((0, 0), (4, 0))).Warnings.Count == 1);
True("taluy hụt có cảnh báo", SectionBuilder.Build(new SectionSpec { Verge = true }, new Pwl((0, -5), (6, -5))).Warnings.Count == 1);

// 13. Ngẫu nhiên: bảo toàn diện tích và mọi shape là vòng kín
var rnd = new Random(7);
for (int k = 0; k < 3000; k++)
{
    var s = new SectionSpec
    {
        Verge = k % 7 != 0,
        Slope = -.04 + .08 * rnd.NextDouble(), WOld = 2 + 3 * rnd.NextDouble(), HBtnMat = .05, BoxBatter = k % 3 == 0 ? rnd.NextDouble() : 0,
        ShoulderWidth = k % 2 * rnd.NextDouble(), MillForMinThickness = k % 5 == 0, BenchHeight = k % 4 == 0 ? .5 : 0
    };
    s.WNew = s.WOld + .3 + 3 * rnd.NextDouble();
    var pts = new List<Pt>(); double x = -1, y = -.3 + .4 * rnd.NextDouble();
    while (x < s.WOld) { pts.Add(new Pt(x, y)); x += .1 + rnd.NextDouble(); y += -.1 + .2 * rnd.NextDouble(); }
    while (x < 45) { pts.Add(new Pt(x, y)); x += .3 + 2 * rnd.NextDouble(); y += -.9 + 1.4 * rnd.NextDouble(); }
    pts.Add(new Pt(46, y));
    var eg = new Pwl(pts); var q = SectionBuilder.Build(s, eg);
    var bed = new Pwl((0, -.12), (s.WNew, s.WNew * s.Slope - .12));
    double net = Pwl.Sub(bed.Slice(0, s.WOld), eg.Slice(0, s.WOld)).Points.Zip(Pwl.Sub(bed.Slice(0, s.WOld), eg.Slice(0, s.WOld)).Points.Skip(1), (a, b) => (b.X - a.X) * (a.Y + b.Y) / 2).Sum();
    Near($"#{k} bù - cào", LevelCodes.Sum(q.Area) - q.Area("CaoBoc"), net, 2e-3);
    var toe = q.Marks.FirstOrDefault(m => m.Code == "Daylight");
    if (!s.Verge) True($"#{k} tắt lề: không ra ngoài mép", toe.Code == null && q.Shapes.SelectMany(z => z.Points).All(p => p.X <= s.WNew + 1e-6));
    if (toe.Code != null || !s.Verge)
    {
        double xe = s.Verge ? toe.Point.X : s.WNew;
        var fg = q.Lines.Where(l => l.Codes.Contains("FG")).SelectMany(l => l.Points).OrderBy(p => p.X).ToList();
        var f = Pwl.Sub(new Pwl(fg).Slice(s.WOld, xe), eg.Slice(s.WOld, xe)).Points;
        double tot = f.Zip(f.Skip(1), (a, b) => (b.X - a.X) * (a.Y + b.Y) / 2).Sum();
        double str = new[] { "CPDD_L1_CapMoRong", "CPDD_L2_CapMoRong", "K98_CapMoRong", "DapNen_K95" }.Sum(q.Area) + (s.WNew - s.WOld) * .12;
        // với mái vát khuôn, mặt nền tại mép cũ có thể thấp hơn bed (khe nêm nằm trong đất cũ) nên vẫn cân bằng
        Near($"#{k} vùng cạp", str - q.Area("DanhCap") - q.Area("DaoNen"), tot, 3e-3);
    }
    var g = new SectionGraph(q);
    foreach (var (code, es) in g.Shapes)
    {
        var deg = es.SelectMany(e => new[] { g.Edges[e].A, g.Edges[e].B }).GroupBy(n => n);
        if (!deg.All(d => d.Count() % 2 == 0)) True($"#{k} {code} kín", false);
    }
}

// 14. Đọc số + danh mục tham số
True("số dấu phẩy", Num.TryParse(" 0,25 ", out double nv) && Math.Abs(nv - .25) < 1e-12); True("từ chối chữ", !Num.TryParse("abc", out _));
var inGroups = ParamCatalog.Groups.SelectMany(g => g.Names).ToList();
inGroups.AddRange(ParamCatalog.BimNames);   // tham số Chạy BIM hiện ở bảng ranh riêng
True("mọi tham số đều có nhóm, không trùng", inGroups.Count == ParamCatalog.All.Count && inGroups.Distinct().Count() == inGroups.Count
    && ParamCatalog.All.All(p => inGroups.Contains(p.Name)));
True("tham số BIM: 1 chế độ + 10 ranh x 2 + mép", ParamCatalog.BimNames.Count == 22 && ParamCatalog.Find("Ranh_10_Loai").IsLong && !ParamCatalog.Find("Ranh_10_Rong").IsLong);
var cpy = new SectionSpec { Bim = true }; var cpy2 = cpy.Clone(); cpy2.Layout.X[0] = 9;
True("Clone sao chép sâu ranh BIM", cpy.Layout.X[0] == 3.5 && cpy2.Bim);
True("BIM: Validate báo loại sai", new SectionSpec { Bim = true, Layout = new BimLayout { KindEdge = 7 } }.Validate() != null && new SectionSpec { Bim = true }.Validate() == null);
var pg = Leveling.PreviewGround(new SectionSpec());
True("mặt đất xem trước dựng đủ vật liệu bù vênh", LevelCodes.All(c => SectionBuilder.Build(new SectionSpec(), pg).Area(c) > 0));

// 16. Chạy BIM: cấp theo ranh đã duyệt
SectionResult Bim(double w, double depth, params (double a, double b, int k)[] seg)
{
    var s = Flat(); s.WNew = w;
    return SectionBuilder.BuildBim(s, seg.Select(q => new BimSegment(q.a, q.b, q.k)).ToList(), EgDepth((0, depth), (40, depth)));
}
r = Bim(4, .05, (0, 4, 1));
Areas("BIM cấp 1", r, ("BTN_BuVenh", 4 * .05)); Near("BIM thảm", r.Area("BTN_Mat"), 4 * .05);
// ép cấp 3 ở chỗ ΔH chỉ 5 cm: dựng đủ lớp nguyên dày, cào phần mặt cũ lấn vào
r = Bim(4, .05, (0, 4, 3));
Areas("BIM cấp 3 ép", r, ("HHBR_TangCuong", 4 * .1), ("CPDD_L1_TangCuong", 4 * .15));
Near("BIM cấp 3 ép: cào", r.Area("CaoBoc"), 4 * .2);
// thứ tự lộn xộn: cấp 1 -> 3 -> 2 -> 4, ΔH 50 cm
r = Bim(4, .5, (0, 1, 1), (1, 2, 3), (2, 3, 2), (3, 4, 4));
Areas("BIM lộn xộn", r, ("BTN_BuVenh", .5), ("HHBR_TangCuong", 3 * .1), ("CPDD_L1_TangCuong", .15), ("CPDD_L1_BuVenh", .25),
    ("HHBR_BuVenh", .4), ("CPDD_L2_TangCuong", .27), ("CPDD_L2_BuVenh", .13));
Near("BIM lộn xộn: không cào", r.Area("CaoBoc"), 0);
True("BIM: điểm ranh cấp", r.Marks.Count(m => m.Code == "RanhCap") == 3);
// chia đoạn từ các ranh
var lay = new BimLayout(); lay.X[0] = 2.5; lay.Kind[0] = 3; lay.X[1] = 1; lay.Kind[1] = 2; lay.X[3] = 7; lay.KindEdge = BimLayout.NewWork;
var warn = new List<string>();
var segs = lay.Resolve(new double?[] { 2.5, 1, null, 7 }, 5, warn);
True("BIM chia đoạn", segs.Count == 3 && segs[0] == new BimSegment(0, 1, 2) && segs[1] == new BimSegment(1, 2.5, 3) && segs[2] == new BimSegment(2.5, 5, 0));
True("BIM ranh ngoài mép báo", warn.Count == 1);
segs = lay.Resolve(new double?[] { 2.5, 2.5005, null, null }, 5, null);
True("BIM ranh trùng bỏ đoạn rỗng", segs.Count == 2 && segs[0] == new BimSegment(0, 2.5, 3));
lay.Kind[1] = 3; segs = lay.Resolve(new double?[] { 2.5, 1 }, 5, null);
True("BIM gộp đoạn cùng loại", segs.Count == 2 && segs[0] == new BimSegment(0, 2.5, 3));
True("BIM loại sai báo lỗi", new BimLayout { KindEdge = 9 }.Validate(LevelingTable.Default()) != null && BimLayout.Default().Validate(LevelingTable.Default()) == null);
// làm mới nằm giữa + mép thuộc cấp bù vênh: cân bằng diện tích, shape kín
foreach (var (seg, depth) in new[] { (new[] { (0.0, 2.0, 1), (2.0, 3.0, 0), (3.0, 5.0, 2) }, .3), (new[] { (0.0, 2.0, 2), (2.0, 5.0, 0) }, 1.0) })
{
    var q = Bim(5, depth, seg);
    var structure = q.Shapes.Where(z => z.Code is not ("BTN_Mat" or "BTN_Mong" or "CaoBoc" or "DaoNen" or "DanhCap")).Sum(z => z.Area);
    if (seg[^1].Item3 != 0) Near("BIM giữa: đắp - đào = bed - EG", structure - q.Area("CaoBoc") - q.Area("DaoNen") - q.Area("DanhCap"), 5 * depth, 1e-6);
    else True("BIM cạp ngoài cùng có taluy", q.Marks.Any(m => m.Code == "Daylight") && q.Area("DapNen_K95") > 0);
    True("BIM có vật liệu cạp", q.Area("CPDD_L1_CapMoRong") > 0);
    var gq = new SectionGraph(q);
    foreach (var (code, es) in gq.Shapes)
        if (!es.SelectMany(e => new[] { gq.Edges[e].A, gq.Edges[e].B }).GroupBy(n => n).All(d => d.Count() % 2 == 0)) True($"BIM {code} kín", false);
}

// 17. Chiều link: nối đỉnh như Civil 3D (link đầu theo chiều lưu, các link sau nối tiếp) phải ra đúng đa giác, không xoắn
void Winding(string what, SectionResult q)
{
    var gq = new SectionGraph(q);
    Near($"{what}: đủ shape", gq.Shapes.Count, q.Shapes.Count);
    for (int i = 0; i < Math.Min(gq.Shapes.Count, q.Shapes.Count); i++)
    {
        var (code, es) = gq.Shapes[i];
        var e0 = gq.Edges[es[0]];
        var v = new List<int> { e0.A, e0.B };
        bool chain = true;
        foreach (int e in es.Skip(1))
        {
            var (a, b) = (gq.Edges[e].A, gq.Edges[e].B);
            if (a != v[^1] && b != v[^1]) { chain = false; break; }
            v.Add(a == v[^1] ? b : a);
        }
        True($"{what}: {code} link đầu thuận chiều, khép kín", chain && v[^1] == v[0]);
        if (chain) Near($"{what}: {code} diện tích theo link", Math.Abs(Region.SignedArea(v.Skip(1).Select(k => gq.Nodes[k].P).ToList())), q.Shapes[i].Area, 1e-2);
    }
}
var egKink = new Pwl((0, -.55), (11, -.5), (13.5, -.51), (14.2, -.8), (21.3, -1.55), (60, -1.6));
Winding("BIM cấp 1 | cấp 2", SectionBuilder.BuildBim(new SectionSpec { Bim = true, WNew = 21.3, Slope = 0 },
    new List<BimSegment> { new(0, 11, 1), new(11, 21.3, 2) }, egKink));
Winding("BIM 4 cấp + cạp", Bim(5, .5, (0, 1, 1), (1, 2, 3), (2, 3, 2), (3, 4, 4), (4, 5, 0)));
foreach (double dip in new[] { -.05, .05, .2, .3, .6 })
    Winding($"Chạy mới {dip}", SectionBuilder.Build(new SectionSpec { ShoulderWidth = 1, Verge = true }, new Pwl((0, -.13 - dip), (3.5, -.25), (8, -3.2), (45, -3.4))));

// 18. Tắt lề + taluy (mặc định): dừng ở mép mặt đường, phần trong mép giữ nguyên; ETW luôn là điểm thứ 2 để nối sub riêng
{
    var on = new SectionSpec { Slope = 0, WOld = 3.5, WNew = 5.5, HBtnMat = .05, Verge = true, ShoulderWidth = 1 };
    var off = on.Clone(); off.Verge = false;
    var ra = SectionBuilder.Build(on, egFill); var rb = SectionBuilder.Build(off, egFill);
    True("mặc định tắt lề + taluy", !new SectionSpec().Verge);
    True("bật: có lề, taluy", ra.Lines.Any(l => l.Codes.Contains("LeDat")) && ra.Lines.Any(l => l.Codes.Contains("TaluyDap")));
    True("tắt: không lề, taluy, cảnh báo", !rb.Lines.Any(l => l.Codes.Contains("LeDat") || l.Codes.Contains("TaluyDap") || l.Codes.Contains("TaluyDao")) && rb.Warnings.Count == 0);
    foreach (var c in new[] { "BTN_Mat", "BTN_Mong", "BTN_BuVenh", "CPDD_L1_CapMoRong", "CPDD_L2_CapMoRong", "K98_CapMoRong" }) Near("tắt lề: giữ nguyên " + c, rb.Area(c), ra.Area(c));
    True("tắt: vẫn đắp nền + đánh cấp dưới cạp", rb.Area("DapNen_K95") > 0 && rb.Area("DanhCap") > 0);
    off.FillRun = 0; True("tắt: không kiểm mái taluy", off.Validate() == null); on.CutRun = 0; True("bật: kiểm mái taluy", on.Validate() != null);
    off.FillRun = 1.5;
    var bimSegs = new List<BimSegment> { new(0, 2, 1), new(2, 5.5, 3) };
    var bimNew = new List<BimSegment> { new(0, 1, 1), new(1, 2, 2), new(2, 5.5, 0) };
    foreach (var (what, q) in new[] { ("bật", ra), ("tắt", rb), ("thiếu EG", SectionBuilder.Build(off, null)), ("BIM cấp", SectionBuilder.BuildBim(off, bimSegs, egFill)), ("BIM cạp", SectionBuilder.BuildBim(off, bimNew, egFill)) })
    {
        var n = new SectionGraph(q).Nodes;
        True($"ETW là điểm thứ 2 ({what})", n[0].Codes.Contains("Crown") && n[1].Codes.Contains("ETW") && Math.Abs(n[1].P.X - 5.5) < 1e-9);
    }
}

// 15. Đóng gói:  dotnet run --project tests/CoreTests -- pack <dll> <pkt> <icon>
if (args.Length == 4 && args[0] == "pack" && fail == 0) { AtcWriter.WritePkt(args[2], args[1], args[3]); Console.WriteLine("Đã tạo " + args[2]); }
Console.WriteLine($"{pass} đạt, {fail} sai");
return fail == 0 ? 0 : 1;
