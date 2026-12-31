using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using BuVenhMoRong.Core;
using static BuVenhMoRong.UI.DiagramKit;
using WPoint = System.Windows.Point;

namespace BuVenhMoRong.UI
{
    /// <summary>
    /// Mặt cắt assembly một bên (từ tim ra), dựng bằng SectionBuilder trên mặt đất giả định: đường cũ dạng nêm,
    /// ngoài mép cũ là mái đắp. Ghi kích thước bề rộng, dốc ngang, mái taluy; tỉ lệ đứng phóng đại để thấy các lớp.
    /// </summary>
    public sealed class SectionDiagram : FrameworkElement
    {
        private const double Exaggeration = 3;   // phóng đại đứng tối đa
        private const double FillDrop = 1.2;     // chiều cao mái đắp cũ của mặt đất giả định (m)

        private SectionSpec _spec = new();
        private string _message;

        public void SetSpec(SectionSpec spec, string message = null)
        {
            _spec = spec ?? new SectionSpec();
            _message = message;
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size available) => new(
            double.IsInfinity(available.Width) ? 900 : available.Width,
            double.IsInfinity(available.Height) ? 360 : available.Height);

        /// <summary>Mặt đất giả định: nêm bù vênh trên đường cũ, rồi mái đắp cũ dốc xuống FillDrop, rồi gần phẳng.</summary>
        internal static Pwl Ground(SectionSpec s)
        {
            double bed = -s.HBtnMat - s.HBtnMong, w = Math.Max(s.WOld, 0.1);
            var pts = Leveling.Wedge(s, w, out _).Points.Select(p => new Pt(p.X, bed + p.X * s.Slope - p.Y)).ToList();
            double yEdge = pts[^1].Y;
            pts.Add(new Pt(w + 2.5 * FillDrop, yEdge - FillDrop));
            pts.Add(new Pt(Math.Max(s.WNew, w) + s.ShoulderWidth + 80, yEdge - FillDrop - 0.4));
            return new Pwl(pts);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
            var Text = TextFactory(this);

            string bad = _message ?? _spec.Validate();
            if (bad != null) { Message(dc, Text, bad, w, h); return; }

            var s = _spec.Clone();
            if (!s.Verge) s.ShoulderWidth = 0;   // không dựng lề, taluy: hình dừng ở mép mặt đường
            List<BimSegment> bim = null;
            if (s.Bim)
            {
                // Chạy BIM: đoạn theo các ranh nhập số; mặt đất giả định coi đường cũ kéo tới hết đoạn bù vênh ngoài cùng
                bim = s.Layout.Resolve(s.Layout.Widths(), s.WNew, null);
                s.WOld = BimLayout.OldExtent(bim);
            }
            s.WOld = Math.Min(Math.Max(0, s.WOld), s.WNew);
            var eg = Ground(s);
            var r = bim != null ? SectionBuilder.BuildBim(s, bim, eg) : SectionBuilder.Build(s, eg);
            double wNew = s.WNew, wOld = s.WOld, xh = wNew + s.ShoulderWidth;
            var toe = r.Marks.Where(m => m.Code == "Daylight").Select(m => (Pt?)m.Point).FirstOrDefault();
            double xEnd = (toe?.X ?? xh + 2) + 1.0;
            var egView = eg.Slice(0, xEnd);

            // Khung vẽ: bên trái chừa chỗ ghi tim, trên cho 2 hàng kích thước, dưới cho chú giải
            const double left = 34, right = 16, topBand = 58;
            var st = StylesFor(s);
            var present = st.Keys.Where(c => r.Shapes.Any(q => q.Code == c));
            double legendBand = LayoutLegend(present, st, Text, left, w - right, out var legend);
            double plotW = Math.Max(10, w - left - right), plotH = Math.Max(10, h - topBand - legendBand - 26);
            var ys = r.Shapes.SelectMany(q => q.Points).Select(p => p.Y).Concat(egView.Points.Select(p => p.Y)).Append(0).ToList();
            double yMax = ys.Max(), yMin = ys.Min();
            double sx = plotW / xEnd, sy = Math.Min(sx * Exaggeration, plotH / Math.Max(yMax - yMin, 1e-3));
            sx = Math.Min(sx, sy);   // không bao giờ nén đứng hơn ngang
            WPoint P(double x, double y) => new(left + x * sx, topBand + (yMax - y) * sy);
            double plotBottom = topBand + (yMax - yMin) * sy;

            foreach (var sh in DrawOrder(r, st)) FillShape(dc, sh, P, st);
            for (int i = 0; i + 1 < egView.Points.Count; i++)
                dc.DrawLine(EgPen, P(egView.Points[i].X, egView.Points[i].Y), P(egView.Points[i + 1].X, egView.Points[i + 1].Y));

            // Mặt hoàn thiện
            var fgPen = Frozen(new Pen(Ink, 1.6));
            foreach (var (codes, pts) in r.Lines.Where(l => l.Codes.Contains("FG")))
                for (int i = 0; i + 1 < pts.Count; i++) dc.DrawLine(fgPen, P(pts[i].X, pts[i].Y), P(pts[i + 1].X, pts[i + 1].Y));

            // Tim
            var axis = Frozen(new Pen(Rgb(0xB0, 0x30, 0x30).ToBrush(), 1) { DashStyle = new DashStyle(new double[] { 10, 3, 2, 3 }, 0) });
            dc.DrawLine(axis, new WPoint(P(0, 0).X, topBand - 50), new WPoint(P(0, 0).X, plotBottom + 6));
            var tim = Text("Tim", 11, Muted);
            dc.DrawText(tim, new WPoint(Math.Max(0, P(0, 0).X - tim.Width - 3), plotBottom - tim.Height));

            foreach (var sh in r.Shapes.Where(q => st.ContainsKey(q.Code) && q.Code is not (ShapeCodes.CaoBoc or ShapeCodes.DanhCap)))
                LabelShape(dc, sh, st, Text, P, sx, sy, 10.5);

            // Kích thước ngang: hàng 1 các đoạn, hàng 2 tổng bề rộng mặt đường mới
            double yTop(double x) => x <= wNew ? x * s.Slope : wNew * s.Slope + (x - wNew) * s.ShoulderSlope;
            double row1 = topBand - 14, row2 = topBand - 38;
            var segs = new List<(double A, double B, string Label)>();
            if (bim != null)
                foreach (var q in bim)
                    segs.Add((q.X0, q.X1, (q.Kind == BimLayout.NewWork ? "Cạp" : BimLayout.KindName(q.Kind, s.Levels)) + " " + M(q.X1 - q.X0)));
            else
            {
                if (wOld > 0.01) segs.Add((0, wOld, "Đường cũ " + M(wOld)));
                if (wNew - wOld > 0.01) segs.Add((wOld, wNew, "Cạp " + M(wNew - wOld)));
            }
            if (s.ShoulderWidth > 0.01) segs.Add((wNew, xh, "Lề " + M(s.ShoulderWidth)));
            if (toe != null && toe.Value.X - xh > 0.01) segs.Add((xh, toe.Value.X, "Taluy " + M(toe.Value.X - xh)));
            foreach (var (a, b, label) in segs) Dim(dc, Text, P(a, 0).X, P(b, 0).X, row1, label);
            Dim(dc, Text, P(0, 0).X, P(wNew, 0).X, row2, (bim != null ? "Mặt đường B = " : "Mặt đường mới B = ") + M(wNew));
            var ext = Frozen(new Pen(DimBrush, 0.6) { DashStyle = new DashStyle(new double[] { 2, 2 }, 0) });
            foreach (double x in segs.SelectMany(q => new[] { q.A, q.B }).Distinct())
                dc.DrawLine(ext, new WPoint(P(x, 0).X, row1 + 4), P(x, x <= xh ? yTop(x) : toe?.Y ?? 0));

            // Dốc ngang mặt đường, lề; mái taluy
            string Pct(double g) => (g * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";
            SlopeText(dc, Text, P(wNew * 0.5, yTop(wNew * 0.5)), "i = " + Pct(s.Slope), above: true);
            if (s.ShoulderWidth > 0.3) SlopeText(dc, Text, P(wNew + s.ShoulderWidth / 2, yTop(wNew + s.ShoulderWidth / 2)), Pct(s.ShoulderSlope), above: true);
            if (toe != null && toe.Value.X - xh > 0.3)
            {
                bool fill = r.Lines.Any(l => l.Codes.Contains("TaluyDap"));
                double xm = (xh + toe.Value.X) / 2, ym = (yTop(xh) + toe.Value.Y) / 2;
                string ratio = "1:" + (fill ? s.FillRun : s.CutRun).ToString("0.##", CultureInfo.InvariantCulture);
                SlopeText(dc, Text, P(xm, ym), (fill ? "Taluy đắp " : "Taluy đào ") + ratio, above: true, dx: 10);
            }

            DrawLegend(dc, legend, st, h - legendBand + 2);
            var note = Text($"Một bên tính từ tim (bên kia đối xứng). Mặt đất giả định. Phóng đại đứng ×{sy / sx:0.#}", 11, Muted);
            dc.DrawText(note, new WPoint(left, plotBottom + 6));
        }

        /// <summary>Đường kích thước ngang có gạch hai đầu, chữ ở giữa phía trên; chữ dài hơn đoạn thì thu nhỏ hoặc bỏ.</summary>
        private static void Dim(DrawingContext dc, TextFn text, double x0, double x1, double y, string label)
        {
            var pen = Frozen(new Pen(DimBrush, 1));
            dc.DrawLine(pen, new WPoint(x0, y), new WPoint(x1, y));
            foreach (double x in new[] { x0, x1 }) dc.DrawLine(pen, new WPoint(x - 3, y + 3), new WPoint(x + 3, y - 3));
            var t = text(label, 11, DimBrush);
            if (t.Width > x1 - x0 - 4)
            {
                var parts = label.Split(' ');
                string num = parts[Math.Max(0, parts.Length - (label.EndsWith(" m") ? 2 : 1))];
                t = text(num, 10.5, DimBrush);   // chỉ còn con số
                if (t.Width > x1 - x0 - 2) return;
            }
            dc.DrawText(t, new WPoint((x0 + x1 - t.Width) / 2, y - t.Height - 1));
        }

        private static void SlopeText(DrawingContext dc, TextFn text, WPoint at, string label, bool above, double dx = 0)
        {
            var t = text(label, 11, Ink);
            var p = new WPoint(at.X - t.Width / 2 + dx, above ? at.Y - t.Height - 3 : at.Y + 3);
            dc.DrawRoundedRectangle(Frozen(new SolidColorBrush(Color.FromArgb(210, 255, 255, 255))), null,
                new Rect(p.X - 2, p.Y, t.Width + 4, t.Height), 2, 2);
            dc.DrawText(t, p);
        }
    }

    internal static class ColorExt
    {
        public static Brush ToBrush(this Color c) => DiagramKit.Frozen(new SolidColorBrush(c));
    }
}
