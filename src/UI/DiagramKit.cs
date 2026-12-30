using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using BuVenhMoRong.Core;
using WPoint = System.Windows.Point;

namespace BuVenhMoRong.UI
{
    /// <summary>Màu, chữ, tô shape, đặt nhãn: dùng chung cho hình nêm bù vênh và hình mặt cắt assembly.</summary>
    internal static class DiagramKit
    {
        /// <summary>Tên + màu theo shape code, theo thứ tự vẽ / chú giải.</summary>
        public sealed class Styles : Dictionary<string, (string Name, Color Fill)> { }

        // Màu quen thuộc cho các vật liệu hay dùng trong bảng cấp; vật liệu khác lấy lần lượt từ Spare.
        private static readonly Dictionary<string, Color> KnownMaterial = new()
        {
            ["BTN"] = Rgb(0xC0, 0x39, 0x2B), ["HHBR"] = Rgb(0x4F, 0x73, 0x9B),
            ["CPDD_L1"] = Rgb(0xD0, 0x84, 0x22), ["CPDD_L2"] = Rgb(0x7E, 0x62, 0x3E),
        };
        private static readonly Color[] Spare =
        {
            Rgb(0x2E, 0x86, 0x7A), Rgb(0x8E, 0x44, 0xAD), Rgb(0xB0, 0x7D, 0x12), Rgb(0x34, 0x5C, 0x8C),
            Rgb(0xA0, 0x3E, 0x6B), Rgb(0x5B, 0x7F, 0x2A), Rgb(0x6D, 0x4C, 0x41),
        };

        /// <summary>Bảng màu của một bộ thông số: lớp thảm, các vật liệu trong bảng cấp, cào bóc, phần cạp.</summary>
        public static Styles StylesFor(SectionSpec s)
        {
            var st = new Styles
            {
                [ShapeCodes.BtnMat] = ("BTN lớp mặt", Rgb(0x2B, 0x2B, 0x2B)),
                [ShapeCodes.BtnMong] = ("BTN lớp móng", Rgb(0x58, 0x58, 0x58)),
            };
            var tb = s.Levels ?? LevelingTable.Default();
            int spare = 0;
            foreach (var m in tb.Materials.Where(m => !string.IsNullOrWhiteSpace(m.Code)))
            {
                var c = KnownMaterial.TryGetValue(m.Code, out var k) ? k : Spare[spare++ % Spare.Length];
                string name = tb.NameOf(m.Code);
                st[ShapeCodes.Full(m.Code)] = (name, c);
                st[ShapeCodes.Bv(m.Code)] = ("BV " + name, Lighter(c));
            }
            st[ShapeCodes.CaoBoc] = ("Cào bóc", Rgb(0x7D, 0x3C, 0x98));
            st[ShapeCodes.CpddL1] = ("Cạp: CPĐD loại 1", Rgb(0xE6, 0xD3, 0x9A));
            st[ShapeCodes.CpddL2] = ("Cạp: CPĐD loại 2", Rgb(0xC9, 0xA2, 0x63));
            st[ShapeCodes.K98] = ("Cạp: đất K98", Rgb(0x9C, 0x6B, 0x3A));
            st[ShapeCodes.DapK95] = ("Đắp K95", Rgb(0xD8, 0xCB, 0xB4));
            st[ShapeCodes.DanhCap] = ("Đánh cấp", Rgb(0x86, 0xA3, 0xB2));
            st[ShapeCodes.DaoNen] = ("Đào nền", Rgb(0xB9, 0xD9, 0xA9));
            return st;
        }

        /// <summary>Lớp có chiều dày không đổi: nhãn ghi kèm H.</summary>
        private static bool IsUniform(string code) => code.EndsWith(ShapeCodes.FullSuffix, StringComparison.Ordinal)
            || code is ShapeCodes.BtnMat or ShapeCodes.BtnMong or ShapeCodes.CpddL1 or ShapeCodes.CpddL2 or ShapeCodes.K98;

        public static readonly Brush EgBrush = Frozen(new SolidColorBrush(Rgb(0x1E, 0x8C, 0x2E)));
        public static readonly Brush Ink = Frozen(new SolidColorBrush(Rgb(0x22, 0x22, 0x22)));
        public static readonly Brush Muted = Frozen(new SolidColorBrush(Rgb(0x6A, 0x6A, 0x6A)));
        public static readonly Brush DimBrush = Frozen(new SolidColorBrush(Rgb(0x1F, 0x5F, 0xA8)));
        public static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        public static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        public static readonly Pen EgPen = Frozen(new Pen(EgBrush, 2) { DashStyle = new DashStyle(new double[] { 4, 2 }, 0) });

        public delegate FormattedText TextFn(string text, double size = 12, Brush brush = null, Typeface face = null);

        public static TextFn TextFactory(Visual v)
        {
            double dip = VisualTreeHelper.GetDpi(v).PixelsPerDip;
            return (t, size, b, f) => new FormattedText(t ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                f ?? Face, size, b ?? Ink, dip);
        }

        public static string Cm(double v) => (v * 100).ToString("0.#", CultureInfo.InvariantCulture) + " cm";
        public static string M(double v) => v.ToString("0.00", CultureInfo.InvariantCulture) + " m";

        /// <summary>Thông báo ở giữa khung khi thông số chưa hợp lệ.</summary>
        public static void Message(DrawingContext dc, TextFn text, string msg, double w, double h)
        {
            var m = text(msg, 13, Muted); m.MaxTextWidth = Math.Max(50, w - 40); m.TextAlignment = TextAlignment.Center;
            dc.DrawText(m, new WPoint(20, Math.Max(0, (h - m.Height) / 2)));
        }

        /// <summary>Thứ tự tô: đào nền dưới cùng, đánh cấp vẽ sau đắp K95 (đắp K95 đã gồm phần đắp trả bậc).</summary>
        public static IEnumerable<ShapeOut> DrawOrder(SectionResult r, Styles st)
        {
            var keys = st.Keys.ToList();
            return r.Shapes.Where(q => st.ContainsKey(q.Code))
                .OrderBy(q => q.Code == ShapeCodes.DaoNen ? -1 : q.Code == ShapeCodes.DanhCap ? keys.Count : keys.IndexOf(q.Code));
        }

        public static void FillShape(DrawingContext dc, ShapeOut sh, Func<double, double, WPoint> P, Styles st)
        {
            var fill = st[sh.Code].Fill;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(P(sh.Points[0].X, sh.Points[0].Y), true, true);
                c.PolyLineTo(sh.Points.Skip(1).Select(p => P(p.X, p.Y)).ToList(), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(Frozen(new SolidColorBrush(fill)), Frozen(new Pen(Frozen(new SolidColorBrush(Darker(fill))), 0.8)), g);
        }

        /// <summary>
        /// Đặt nhãn tại chỗ shape dày nhất mà chữ còn nằm gọn theo chiều ngang; bỏ qua nếu không vừa.
        /// Lớp dày đều ghi kèm chiều dày đo ngay trên shape (cùng vật liệu có thể dày khác nhau ở từng cấp).
        /// </summary>
        public static void LabelShape(DrawingContext dc, ShapeOut sh, Styles st, TextFn text,
            Func<double, double, WPoint> P, double sx, double sy, double size = 11)
        {
            var (name, fill) = st[sh.Code];
            double x0 = sh.Points.Min(p => p.X), x1 = sh.Points.Max(p => p.X);
            string label = name;
            if (IsUniform(sh.Code))
            {
                var mid0 = Cross(sh.Points, (x0 + x1) / 2);
                if (mid0.Count >= 2) label += ", H = " + Cm(Math.Round((mid0.Max() - mid0.Min()) * 1000) / 1000);
            }
            bool dark = 0.299 * fill.R + 0.587 * fill.G + 0.114 * fill.B < 140;
            var t = text(label, size, dark ? Brushes.White : Ink);
            double half = (t.Width / 2 + 4) / sx;
            if (x1 - x0 < 2 * half) return;
            double need = (t.Height + 2) / sy, mid = (x0 + x1) / 2, best = -1, bx = 0, bTop = 0;
            for (int i = 0; i <= 12; i++)
            {
                double x = x0 + half + (x1 - x0 - 2 * half) * i / 12;
                // bề dày nhỏ nhất trên đoạn chữ chiếm chỗ
                double thin = double.PositiveInfinity, top = 0;
                foreach (double xx in new[] { x - half, x, x + half })
                {
                    var ys = Cross(sh.Points, Math.Clamp(xx, x0 + 1e-6, x1 - 1e-6));
                    if (ys.Count < 2) { thin = 0; break; }
                    thin = Math.Min(thin, ys.Max() - ys.Min());
                    if (xx == x) top = (ys.Max() + ys.Min()) / 2;
                }
                // đủ dày thì ưu tiên gần giữa shape
                double score = Math.Min(thin, need * 1.5);
                if (score > best + 1e-9 || Math.Abs(score - best) <= 1e-9 && Math.Abs(x - mid) < Math.Abs(bx - mid))
                { best = score; bx = x; bTop = top; }
            }
            if (best < need) return;
            var c = P(bx, bTop);
            dc.DrawText(t, new WPoint(c.X - t.Width / 2, c.Y - t.Height / 2));
        }

        /// <summary>Cao độ các giao điểm của đường đứng x với biên đa giác.</summary>
        public static List<double> Cross(IReadOnlyList<Pt> poly, double x)
        {
            var ys = new List<double>();
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                if ((a.X <= x && b.X > x) || (b.X <= x && a.X > x))
                    ys.Add(a.Y + (x - a.X) / (b.X - a.X) * (b.Y - a.Y));
            }
            return ys;
        }

        /// <summary>Xếp chú giải thành nhiều dòng nếu cần; trả về chiều cao dải chú giải.</summary>
        public static double LayoutLegend(IEnumerable<string> codes, Styles st, TextFn text, double left, double right,
            out List<(WPoint At, string Code, FormattedText T)> items)
        {
            items = new List<(WPoint, string, FormattedText)>();
            double lx = left, ly = 0, rowH = 20;
            foreach (var (code, t) in codes.Select(c => (c, text(st[c].Name, 11.5))).Append(("", text("Mặt đường cũ / tự nhiên", 11.5))))
            {
                double iw = (code == "" ? 26 : 19) + t.Width + 14;
                if (lx + iw > right && lx > left) { lx = left; ly += rowH; }
                items.Add((new WPoint(lx, ly), code, t));
                lx += iw;
            }
            return ly + rowH + 4;
        }

        public static void DrawLegend(DrawingContext dc, List<(WPoint At, string Code, FormattedText T)> items, Styles st, double top)
        {
            foreach (var (at, code, t) in items)
            {
                double y0 = top + at.Y;
                if (code == "")
                {
                    dc.DrawLine(EgPen, new WPoint(at.X, y0 + 8), new WPoint(at.X + 21, y0 + 8));
                    dc.DrawText(t, new WPoint(at.X + 26, y0));
                }
                else
                {
                    dc.DrawRectangle(Frozen(new SolidColorBrush(st[code].Fill)), null, new Rect(at.X, y0 + 2, 14, 11));
                    dc.DrawText(t, new WPoint(at.X + 19, y0));
                }
            }
        }

        public static void Fit(FormattedText t, double width)
        {
            t.MaxTextWidth = Math.Max(1, width); t.TextAlignment = TextAlignment.Center; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis;
        }

        public static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
        public static Color Lighter(Color c) => Color.FromRgb((byte)(c.R + (255 - c.R) * 0.5), (byte)(c.G + (255 - c.G) * 0.5), (byte)(c.B + (255 - c.B) * 0.5));
        public static Color Darker(Color c) => Color.FromRgb((byte)(c.R * 0.6), (byte)(c.G * 0.6), (byte)(c.B * 0.6));
        public static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    }
}
