using System;
using System.Collections.Generic;
using System.Linq;

namespace BuVenhMoRong.Core
{
    /// <summary>Thông số một mặt cắt. Đơn vị mét; mái dốc ghi theo tỉ lệ ngang:đứng (1.5 = 1:1.5).</summary>
    public sealed class SectionSpec
    {
        public double WNew = 5.5, WOld = 3.5, Slope = -0.02;
        public double HBtnMat = 0.06, HBtnMong = 0.07;
        public double HBtnMin = 0.03;
        /// <summary>Bảng cấp bù vênh; lưu trong tham số chuỗi ParamCatalog.LevelsParam.</summary>
        public LevelingTable Levels = LevelingTable.Default();
        public bool MillForMinThickness = false;
        /// <summary>Chạy BIM: cấp bù vênh theo ranh đã duyệt (Layout) thay cho tự chọn theo ΔH.</summary>
        public bool Bim = false;
        public BimLayout Layout = BimLayout.Default();
        public double HL1 = 0.18, HL2 = 0.30, HK98 = 0.30, BoxBatter = 0.0;
        /// <summary>Dựng lề đất + taluy trong subassembly này. Mặc định tắt: dừng ở mép mặt đường (điểm ETW) để nối subassembly lề / taluy riêng.</summary>
        public bool Verge = false;
        public double ShoulderWidth = 0.0, ShoulderSlope = -0.04;
        public double FillRun = 1.5, CutRun = 1.0;
        public double BenchWidth = 1.0, BenchHeight = 0.0, BenchMinSlope = 0.20;
        public double SearchWidth = 30.0, StepScan = 0.25;

        public SectionSpec Clone()
        {
            var c = (SectionSpec)MemberwiseClone();
            c.Levels = (Levels ?? LevelingTable.Default()).Clone();
            c.Layout = (Layout ?? BimLayout.Default()).Clone();
            return c;
        }

        public string Validate()
        {
            var errs = ParamCatalog.All.Where(p => p.NonNegative && p.Get(this) < 0 && (Verge || !ParamCatalog.VergeNames.Contains(p.Name)))
                .Select(p => p.Name + " không được âm").ToList();
            if (WNew <= 0) errs.Add("DefaultWidth phải lớn hơn 0");
            var lv = (Levels ?? LevelingTable.Default()).Validate();
            if (lv != null) errs.Add(lv);
            else if (MillForMinThickness && Levels.Tiers.Count > 1 && HBtnMin > LevelingTable.Start(Levels.Tiers[1]))
                errs.Add("H_BTN_BuVenh_Min lớn hơn ngưỡng của cấp 2");
            if (Verge && (FillRun <= 0 || CutRun <= 0)) errs.Add("Mái taluy đào/đắp phải lớn hơn 0");
            if (Bim && lv == null) { var bl = (Layout ?? BimLayout.Default()).Validate(Levels); if (bl != null) errs.Add(bl); }
            return errs.Count == 0 ? null : string.Join("; ", errs);
        }
    }

    public enum ParamKind { Distance, Grade, SlopeRatio, YesNo, Integer }

    public sealed record ParamDef(
        string Name, string Display, string Description, ParamKind Kind,
        bool NonNegative,
        Func<SectionSpec, double> Get, Action<SectionSpec, double> Set)
    {
        /// <summary>Lưu bằng ParamsLong (có / không, số nguyên) thay cho ParamsDouble.</summary>
        public bool IsLong => Kind is ParamKind.YesNo or ParamKind.Integer;
    }

    /// <summary>Danh mục duy nhất: subassembly, file .atc và form WPF đều đọc từ đây nên không thể lệch nhau.</summary>
    public static class ParamCatalog
    {
        private static ParamDef D(string n, string d, string desc, Func<SectionSpec, double> g,
            Action<SectionSpec, double> s, ParamKind k = ParamKind.Distance, bool nonNeg = true) =>
            new ParamDef(n, d, desc, k, nonNeg, g, s);

        public static readonly IReadOnlyList<ParamDef> All = new[]
        {
            D("DefaultWidth", "Bề rộng nửa đường mới", "Dùng khi không gán target NewRoadEdge (Chạy BIM: mép mặt đường ngoài cùng)", s => s.WNew, (s, v) => s.WNew = v),
            D("DefaultOldWidth", "Bề rộng nửa đường cũ", "Dùng khi không gán target OldRoadEdge", s => s.WOld, (s, v) => s.WOld = v),
            D("Slope", "Dốc ngang mặt đường", "Âm = dốc ra ngoài. Chạy BIM: dùng khi không gán target cao độ CaoDoMep", s => s.Slope, (s, v) => s.Slope = v, ParamKind.Grade, nonNeg: false),
            D("H_BTN_Mat", "BTN lớp mặt", "Thảm tăng cường, trải toàn bộ bề rộng", s => s.HBtnMat, (s, v) => s.HBtnMat = v),
            D("H_BTN_Mong", "BTN lớp móng", "Thảm tăng cường, trải toàn bộ bề rộng", s => s.HBtnMong, (s, v) => s.HBtnMong = v),
            D("H_BTN_BuVenh_Min", "Bù vênh cấp đầu: dày min", "Cấp đầu tiên: chỉ dùng khi bật 'Cào tạo nhám cho đủ chiều dày min'", s => s.HBtnMin, (s, v) => s.HBtnMin = v),
            D("CaoTaoNham", "Cào tạo nhám cho đủ chiều dày min", "Có: nơi bù vênh mỏng hơn min thì cào sâu thêm để BTN bù vênh đạt min", s => s.MillForMinThickness ? 1 : 0, (s, v) => s.MillForMinThickness = v != 0, ParamKind.YesNo),
            D("H_CPDD_L1_New", "Cạp: CPĐD loại 1", "0 = bỏ lớp", s => s.HL1, (s, v) => s.HL1 = v),
            D("H_CPDD_L2_New", "Cạp: CPĐD loại 2", "0 = bỏ lớp", s => s.HL2, (s, v) => s.HL2 = v),
            D("H_K98_New", "Cạp: đất K98", "0 = bỏ lớp", s => s.HK98, (s, v) => s.HK98 = v),
            D("Mai_VatKhuon", "Vát mép khuôn (ngang:đứng)", "Mái vát tại mép đường cũ khi đào khuôn; 0 = thẳng đứng", s => s.BoxBatter, (s, v) => s.BoxBatter = v, ParamKind.SlopeRatio),
            D(VergeParam, "Dựng lề đất + taluy", "Không: dừng ở mép mặt đường, nối subassembly lề / taluy riêng vào điểm ETW. Có: dựng lề + taluy ngay trong subassembly này", s => s.Verge ? 1 : 0, (s, v) => s.Verge = v != 0, ParamKind.YesNo),
            D("B_Le", "Bề rộng lề đất", "0 = taluy bắt đầu ngay tại mép mặt đường mới", s => s.ShoulderWidth, (s, v) => s.ShoulderWidth = v),
            D("Slope_Le", "Dốc ngang lề đất", "Âm = dốc ra ngoài", s => s.ShoulderSlope, (s, v) => s.ShoulderSlope = v, ParamKind.Grade, nonNeg: false),
            D("Mai_TaluyDap", "Taluy đắp (ngang:đứng)", "1.5 = 1:1.5", s => s.FillRun, (s, v) => s.FillRun = v, ParamKind.SlopeRatio),
            D("Mai_TaluyDao", "Taluy đào (ngang:đứng)", "1.0 = 1:1", s => s.CutRun, (s, v) => s.CutRun = v, ParamKind.SlopeRatio),
            D("BenchingWidth", "Đánh cấp: bề rộng bậc", "0 = không đánh cấp", s => s.BenchWidth, (s, v) => s.BenchWidth = v),
            D("BenchingHeight", "Đánh cấp: chiều cao bậc tối đa", "0 = không giới hạn", s => s.BenchHeight, (s, v) => s.BenchHeight = v),
            D("BenchingMinSlope", "Đánh cấp khi dốc ngang ≥", "Dốc ngang tự nhiên nhỏ hơn trị số này thì không đánh cấp", s => s.BenchMinSlope, (s, v) => s.BenchMinSlope = v, ParamKind.Grade),
            D("SearchWidth", "Phạm vi dò chân taluy", "Tính từ mép mặt đường mới", s => s.SearchWidth, (s, v) => s.SearchWidth = v),
            D("StepScan", "Bước quét dự phòng", "Chỉ dùng khi không lấy được mặt cắt chính xác của bề mặt", s => s.StepScan, (s, v) => s.StepScan = v),
        }.Concat(BimDefs()).ToList();

        /// <summary>Tham số riêng của "Chạy BIM": chế độ, 10 ô ranh (bề rộng + loại đoạn), loại đoạn tới mép mặt đường.</summary>
        private static IEnumerable<ParamDef> BimDefs()
        {
            yield return D(BimModeParam, "Chạy BIM", "Có: cấp bù vênh theo các ranh đã duyệt (target Ranh_01..Ranh_10), không tự chọn theo ΔH",
                s => s.Bim ? 1 : 0, (s, v) => s.Bim = v != 0, ParamKind.YesNo);
            for (int i = 0; i < BimLayout.Slots; i++)
            {
                int k = i;
                yield return D(BimLayout.XParam(k), $"Ranh {k + 1}: bề rộng", $"Chạy BIM: dùng khi không gán target {BimLayout.TargetName(k)}; 0 = không dùng",
                    s => s.Layout.X[k], (s, v) => s.Layout.X[k] = v);
                yield return D(BimLayout.KindParam(k), $"Ranh {k + 1}: loại đoạn", "Đoạn từ ranh trước tới ranh này: 0 = làm mới (cạp), 1, 2, ... = cấp bù vênh",
                    s => s.Layout.Kind[k], (s, v) => s.Layout.Kind[k] = (int)Math.Round(v), ParamKind.Integer);
            }
            yield return D(BimLayout.KindEdgeParam, "Mép mặt đường: loại đoạn", "Đoạn từ ranh cuối tới mép mặt đường: 0 = làm mới (cạp), 1, 2, ... = cấp bù vênh",
                s => s.Layout.KindEdge, (s, v) => s.Layout.KindEdge = (int)Math.Round(v), ParamKind.Integer);
        }

        public const string BimModeParam = "CheDo_BIM", VergeParam = "Co_LeTaluy";

        /// <summary>Tham số chỉ có tác dụng khi dựng lề + taluy (Co_LeTaluy = Có).</summary>
        public static readonly IReadOnlyList<string> VergeNames = new[] { "B_Le", "Slope_Le", "Mai_TaluyDap", "Mai_TaluyDao", "SearchWidth" };

        /// <summary>Tham số chỉ hiện ở tab "Chạy BIM" (không nằm trong Groups).</summary>
        public static readonly IReadOnlyList<string> BimNames = BimDefs().Select(p => p.Name).ToList();


        /// <summary>Tham số chuỗi chứa bảng cấp bù vênh (JSON).</summary>
        public const string LevelsParam = "BangCap_BuVenh";

        /// <summary>Nhóm hiển thị trong BVM_CAUHINH, theo thứ tự; bảng cấp hiện ngay sau nhóm bù vênh.</summary>
        public static readonly (string Title, string[] Names)[] Groups =
        {
            ("Mặt đường", new[] { "DefaultOldWidth", "DefaultWidth", "Slope", "H_BTN_Mat", "H_BTN_Mong" }),
            ("Bù vênh", new[] { "H_BTN_BuVenh_Min", "CaoTaoNham" }),
            ("Cạp mở rộng", new[] { "H_CPDD_L1_New", "H_CPDD_L2_New", "H_K98_New", "Mai_VatKhuon" }),
            ("Lề và taluy", new[] { VergeParam, "B_Le", "Slope_Le", "Mai_TaluyDap", "Mai_TaluyDao" }),
            ("Đánh cấp", new[] { "BenchingWidth", "BenchingHeight", "BenchingMinSlope" }),
            ("Dò địa hình", new[] { "SearchWidth", "StepScan" }),
        };

        public static ParamDef Find(string name) => All.FirstOrDefault(p => p.Name == name);
    }

    public static class ShapeCodes
    {
        public const string BtnMat = "BTN_Mat", BtnMong = "BTN_Mong", CaoBoc = "CaoBoc",
            CpddL1 = "CPDD_L1_CapMoRong", CpddL2 = "CPDD_L2_CapMoRong", K98 = "K98_CapMoRong", DapK95 = "DapNen_K95",
            DanhCap = "DanhCap", DaoNen = "DaoNen";
        public const string FullSuffix = "_TangCuong", BvSuffix = "_BuVenh";

        /// <summary>Shape lớp nguyên dày / lớp bù vênh của một vật liệu trong bảng cấp.</summary>
        public static string Full(string material) => material + FullSuffix;
        public static string Bv(string material) => material + BvSuffix;

        public static readonly string[] Fixed = { BtnMat, BtnMong, CaoBoc, CpddL1, CpddL2, K98, DapK95, DanhCap, DaoNen };

        /// <summary>Shape code theo bảng cấp (lớp nguyên dày + lớp bù vênh), theo thứ tự cấp.</summary>
        public static IReadOnlyList<string> LevelingCodes(SectionSpec s) => Leveling.Tiers(s)
            .SelectMany(t => t.Layers.Select(l => l.Code).Append(t.BvCode)).Distinct().ToList();

        /// <summary>Mọi shape code của một bộ thông số: mã cố định + mã theo bảng cấp.</summary>
        public static IReadOnlyList<string> All(SectionSpec s) =>
            Fixed.Take(2).Concat(LevelingCodes(s)).Concat(Fixed.Skip(2)).Distinct().ToList();
    }
}

namespace BuVenhMoRong.Core
{
    public static class Num
    {
        /// <summary>Nhận cả dấu phẩy lẫn dấu chấm thập phân.</summary>
        public static bool TryParse(string text, out double v) =>
            double.TryParse((text ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out v)
            && !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
