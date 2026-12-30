using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.Runtime;
using BuVenhMoRong.Core;
using Surface = Autodesk.Civil.DatabaseServices.Surface;

namespace BuVenhMoRong.Civil
{
    internal static class EgSampler
    {
        /// <summary>
        /// Mặt cắt bề mặt trong hệ cục bộ. Trước tiên dùng SampleSection để có đúng các đỉnh gãy của TIN;
        /// nếu bề mặt không phủ hết phạm vi thì quét điểm, dừng tại mép bề mặt.
        /// </summary>
        public static Pwl Sample(CorridorState cs, Surface surface, Alignment align, double station,
            double off0, double z0, double flip, double wNew, double search, double step)
        {
            double reach = LastCovered(surface, align, station, off0, flip, wNew + search, Math.Max(step, 0.05));
            if (double.IsNaN(reach)) return null;

            var pts = Exact(cs, surface, align, station, off0, z0, flip, reach);
            if (pts == null || pts[0].X > 1e-3 || pts[^1].X < reach - 1e-3)
                pts = Grid(surface, align, station, off0, z0, flip, reach, Math.Max(step, 0.05));
            return pts == null || pts.Count < 2 ? null : new Pwl(pts);
        }

        private static List<Pt> Exact(CorridorState cs, Surface surface, Alignment align, double station,
            double off0, double z0, double flip, double reach)
        {
            try
            {
                if (!Elevation(surface, align, station, off0, out double za) ||
                    !Elevation(surface, align, station, off0 + flip * reach, out double zb)) return null;
                var a = new PointInMem { Station = station, Offset = off0, Elevation = za };
                var b = new PointInMem { Station = station, Offset = off0 + flip * reach, Elevation = zb };
                var raw = new List<Pt>();
                foreach (SampledSectionLink l in cs.SampleSection(surface.ObjectId, align.ObjectId, a, b))
                {
                    raw.Add(new Pt(flip * (l.StartPointOffset - off0), l.StartPointElevation - z0));
                    raw.Add(new Pt(flip * (l.EndPointOffset - off0), l.EndPointElevation - z0));
                }
                if (raw.Count < 2) return null;
                var pts = new List<Pt>();
                foreach (var p in raw.OrderBy(p => p.X))
                    if (pts.Count == 0 || p.X - pts[^1].X > 1e-6) pts.Add(p);
                return pts;
            }
            catch (System.Exception) { return null; }
        }

        private static List<Pt> Grid(Surface surface, Alignment align, double station,
            double off0, double z0, double flip, double reach, double step)
        {
            var pts = new List<Pt>();
            int n = Math.Max(1, (int)Math.Ceiling(reach / step));
            for (int i = 0; i <= n; i++)
            {
                double x = reach * i / n;
                if (!Elevation(surface, align, station, off0 + flip * x, out double z)) break;
                pts.Add(new Pt(x, z - z0));
            }
            return pts;
        }

        /// <summary>Điểm xa nhất còn nằm trên bề mặt, tính liên tục từ tim ra. NaN nếu tim đã ngoài bề mặt.</summary>
        private static double LastCovered(Surface s, Alignment a, double sta, double off0, double flip, double max, double step)
        {
            if (!Elevation(s, a, sta, off0, out _)) return double.NaN;
            double ok = 0;
            while (ok < max)
            {
                double next = Math.Min(max, ok + step);
                if (Elevation(s, a, sta, off0 + flip * next, out _)) { ok = next; continue; }
                double lo = ok, hi = next;
                for (int i = 0; i < 12; i++)
                {
                    double m = (lo + hi) / 2;
                    if (Elevation(s, a, sta, off0 + flip * m, out _)) lo = m; else hi = m;
                }
                return lo;
            }
            return ok;
        }

        private static bool Elevation(Surface s, Alignment a, double station, double offset, out double z)
        {
            z = 0;
            try
            {
                double e = 0, n = 0;
                a.PointLocation(station, offset, ref e, ref n);
                z = s.FindElevationAtXY(e, n);
                return true;
            }
            catch (System.Exception) { return false; }   // ngoài biên bề mặt
        }
    }
}
