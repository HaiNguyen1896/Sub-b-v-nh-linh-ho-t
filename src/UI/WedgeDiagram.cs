using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using BuVenhMoRong.Core;
using static BuVenhMoRong.UI.DiagramKit;
using WPoint = System.Windows.Point;

namespace BuVenhMoRong.UI
{
    /// <summary>
    /// Hình nêm bù vênh theo cấp: mặt đường cũ giả định có ΔH tăng dần qua cả 4 cấp, chia vật liệu bằng chính
    /// SectionBuilder nên hình luôn khớp với cách plugin dựng corridor. Dùng trong BVM_CAUHINH và để xuất ảnh tài liệu.
    /// Vẽ với dốc ngang 0 cho dễ đọc; chiều đứng được phóng đại.
    /// </summary>
    public sealed class WedgeDiagram : FrameworkElement
    {
        private const double W = 8.0;   // bề rộng nêm (m)
        private const double Exaggeration = 30;   // phóng đại đứng tối đa

        private SectionSpec _spec = new();
        private string _message;

        /// <summary>Thông số để vẽ; null = mặc định. Chỉ dùng phần bù vênh (chiều dày thảm, các cấp, cào tạo nhám).</summary>
        public void SetSpec(SectionSpec spec, string message = null)
        {
            _spec = spec ?? new SectionSpec();
            _message = message;
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size available) => new(
            double.IsInfinity(available.Width) ? 900 : available.Width,
            double.IsInfinity(available.Height) ? 300 : available.Height);

        internal static (SectionResult Result, Pwl Eg, double[] MarksX) Compute(SectionSpec spec)
        {
            var s = spec.Clone();
            s.WOld = s.WNew = W;
            s.Slope = 0;
            double bed = -s.HBtnMat - s.HBtnMong;
            var dh = Leveling.Wedge(s, W, out var marks);
            var eg = new Pwl(dh.Points.Select(p => new Pt(p.X, bed - p.Y)));
            return (SectionBuilder.Build(s, eg), eg, marks);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
            var Text = TextFactory(this);

            string bad = _message ?? _spec.Validate();
            if (bad != null) { Message(dc, Text, bad, w, h); return; }

            var s = _spec;
            var tiers = Leveling.Tiers(s);
            var (r, eg, marks) = Compute(s);

            const double left = 16, right = 16, topBand = 30, zoneBand = 40;
            var st = StylesFor(s);
            var present = st.Keys.Where(c => r.Shapes.Any(q => q.Code == c));
            double legendBand = LayoutLegend(present, st, Text, left, w - right, out var legend);

            // Khung vẽ
            double plotW = Math.Max(10, w - left - right), plotH = Math.Max(10, h - topBand - zoneBand - legendBand - 6);
            double yMax = 0, yMin = eg.Points.Min(p => p.Y);
            double sx = plotW / W, sy = Math.Min(sx * Exaggeration, plotH / Math.Max(yMax - yMin, 1e-3));
            WPoint P(double x, double y) => new(left + x * sx, topBand + (yMax - y) * sy);
            double plotBottom = topBand + (yMax - yMin) * sy;

            foreach (var sh in DrawOrder(r, st)) FillShape(dc, sh, P, st);
            for (int i = 0; i + 1 < eg.Points.Count; i++)
                dc.DrawLine(EgPen, P(eg.Points[i].X, eg.Points[i].Y), P(eg.Points[i + 1].X, eg.Points[i + 1].Y));

            // Ranh giới cấp: đường đứng + ngưỡng ΔH ở dải trên
            var guide = Frozen(new Pen(Muted, 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) });
            double lastLabelRight = double.NegativeInfinity;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (i > 0 && tiers[i].From <= tiers[i - 1].From + 1e-9) continue;   // cấp rỗng
                var a = P(marks[i], 0);
                dc.DrawLine(guide, new WPoint(a.X, topBand - 4), new WPoint(a.X, plotBottom + zoneBand));
                var t = Text("ΔH = " + (i == 0 ? "0" : Cm(tiers[i].From)), 12, Ink, Bold);
                double tx = Math.Clamp(a.X - t.Width / 2, 0, Math.Max(0, w - t.Width));
                if (tx < lastLabelRight + 6) continue;
                dc.DrawText(t, new WPoint(tx, 5));
                lastLabelRight = tx + t.Width;
            }

            // Mũi tên ΔH trong cấp 4
            double xa = marks[^1] + 0.12 * (W - marks[^1]), yb = -s.HBtnMat - s.HBtnMong, yg = eg.Left(xa);
            var arrowPen = Frozen(new Pen(Ink, 1.2));
            WPoint pb = P(xa, yb), pg = P(xa, yg);
            dc.DrawLine(arrowPen, pb, pg);
            foreach (var (tip, dir) in new[] { (pb, 1.0), (pg, -1.0) })
            {
                dc.DrawLine(arrowPen, tip, new WPoint(tip.X - 4, tip.Y + dir * 7));
                dc.DrawLine(arrowPen, tip, new WPoint(tip.X + 4, tip.Y + dir * 7));
            }
            var dhText = Text("ΔH", 13, Ink, Bold);
            var dhAt = new WPoint(pb.X + 6, (pb.Y + pg.Y - dhText.Height) / 2);
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(dhAt.X - 2, dhAt.Y, dhText.Width + 4, dhText.Height), 2, 2);
            dc.DrawText(dhText, dhAt);

            // Nhãn vẽ sau đường ranh giới và mũi tên để không bị đè
            foreach (var sh in r.Shapes.Where(q => st.ContainsKey(q.Code) && q.Code != ShapeCodes.CaoBoc))
                LabelShape(dc, sh, st, Text, P, sx, sy);

            // Dải cấp
            var zones = new List<(double A, double B, string Name, string Rule)> { (0, marks[0], "Cào bóc", "ΔH ≤ 0") };
            for (int i = 0; i < tiers.Count; i++)
            {
                var t = tiers[i];
                string rule = double.IsInfinity(t.To) ? $"{t.BvName}, ΔH ≥ {Cm(t.From)}" : $"{t.BvName} tới {Cm(t.To - t.From)}";
                if (i == 0 && s.MillForMinThickness && s.HBtnMin > 0) rule += $", mỏng hơn {Cm(s.HBtnMin)} cào thêm";
                zones.Add((marks[i], i + 1 < tiers.Count ? marks[i + 1] : W, t.Name, rule));
            }
            double zy = plotBottom + 6;
            foreach (var (a, b, name, rule) in zones)
            {
                double xa0 = P(a, 0).X, xb0 = P(b, 0).X, zw = Math.Max(20, xb0 - xa0 - 6);
                var n = Text(name, 12, Ink, Bold); Fit(n, zw);
                var u = Text(rule, 11, Muted); Fit(u, zw);
                dc.DrawText(n, new WPoint(xa0 + 3, zy));
                dc.DrawText(u, new WPoint(xa0 + 3, zy + n.Height));
            }

            DrawLegend(dc, legend, st, h - legendBand + 2);
            var ex = Text($"Phóng đại đứng ×{sy / sx:0}", 11, Muted);
            if (lastLabelRight < w - right - ex.Width - 12) dc.DrawText(ex, new WPoint(w - right - ex.Width, 6));
        }
    }
}
