using System;
using System.Collections.Generic;
using System.Linq;

namespace BuVenhMoRong.Core
{
    public readonly record struct Pt(double X, double Y);

    /// <summary>
    /// Đường gãy khúc y = f(x), x không giảm. Cho phép hai điểm trùng x (bước nhảy đứng),
    /// vì vậy giá trị tại x được hỏi riêng theo phía trái / phía phải.
    /// </summary>
    public sealed class Pwl
    {
        private const double Tol = 1e-9;
        private readonly List<Pt> _p;

        public Pwl(IEnumerable<Pt> points)
        {
            _p = new List<Pt>();
            foreach (var q in points)
            {
                if (_p.Count > 0)
                {
                    var last = _p[^1];
                    if (q.X < last.X - Tol) throw new ArgumentException("Các điểm phải có x không giảm.");
                    if (Math.Abs(q.X - last.X) <= Tol && Math.Abs(q.Y - last.Y) <= Tol) continue;
                }
                _p.Add(q);
            }
            if (_p.Count == 0) throw new ArgumentException("Đường gãy khúc rỗng.");
        }

        public Pwl(params (double x, double y)[] points) : this(points.Select(t => new Pt(t.x, t.y))) { }

        public IReadOnlyList<Pt> Points => _p;
        public double MinX => _p[0].X;
        public double MaxX => _p[^1].X;

        /// <summary>Giá trị khi tiến tới x từ bên phải (đầu trái của đoạn kế tiếp).</summary>
        public double Right(double x)
        {
            if (x < MinX) return _p[0].Y;
            for (int i = _p.Count - 1; i >= 0; i--)
                if (_p[i].X <= x + Tol)
                    return i == _p.Count - 1 ? _p[i].Y : Lerp(_p[i], _p[i + 1], x);
            return _p[0].Y;
        }

        /// <summary>Giá trị khi tiến tới x từ bên trái (đầu phải của đoạn liền trước).</summary>
        public double Left(double x)
        {
            if (x > MaxX) return _p[^1].Y;
            for (int i = 0; i < _p.Count; i++)
                if (_p[i].X >= x - Tol)
                    return i == 0 ? _p[0].Y : Lerp(_p[i - 1], _p[i], x);
            return _p[^1].Y;
        }

        private static double Lerp(Pt a, Pt b, double x)
        {
            double w = b.X - a.X;
            if (w <= Tol) return Math.Abs(x - a.X) <= Tol ? a.Y : b.Y;
            double t = Math.Clamp((x - a.X) / w, 0, 1);
            return a.Y + t * (b.Y - a.Y);
        }

        public Pwl Offset(double dy) => new Pwl(_p.Select(q => new Pt(q.X, q.Y + dy)));

        public Pwl Slice(double xa, double xb)
        {
            var r = new List<Pt> { new Pt(xa, Right(xa)) };
            r.AddRange(_p.Where(q => q.X > xa + Tol && q.X < xb - Tol));
            r.Add(new Pt(xb, Left(xb)));
            return new Pwl(r);
        }

        /// <summary>Nối tiếp; chênh cao độ tại điểm nối trở thành bước nhảy đứng.</summary>
        public Pwl Then(Pwl next) => new Pwl(_p.Concat(next._p));

        public static Pwl Max(Pwl a, Pwl b) => Combine(a, b, Math.Max);
        public static Pwl Min(Pwl a, Pwl b) => Combine(a, b, Math.Min);
        public static Pwl Sub(Pwl a, Pwl b) => Combine(a, b, (u, v) => u - v);

        private static Pwl Combine(Pwl a, Pwl b, Func<double, double, double> f)
        {
            double xa = Math.Max(a.MinX, b.MinX), xb = Math.Min(a.MaxX, b.MaxX);
            var r = new List<Pt>();
            foreach (var c in Cells(a, b, xa, xb))
            {
                r.Add(new Pt(c.X0, f(c.A0, c.B0)));
                r.Add(new Pt(c.X1, f(c.A1, c.B1)));
            }
            if (r.Count == 0) r.Add(new Pt(xa, f(a.Right(xa), b.Right(xa))));
            return new Pwl(r);
        }

        /// <summary>Đoạn con mà trên đó cả hai đường đều thẳng và không cắt nhau bên trong.</summary>
        internal readonly record struct Cell(double X0, double X1, double A0, double A1, double B0, double B1);

        internal static IEnumerable<Cell> Cells(Pwl a, Pwl b, double xa, double xb)
        {
            var xs = a._p.Concat(b._p).Select(q => q.X)
                .Where(x => x > xa + Tol && x < xb - Tol)
                .Append(xa).Append(xb).OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double x0 = xs[i], x1 = xs[i + 1];
                if (x1 - x0 <= Tol) continue;
                double a0 = a.Right(x0), a1 = a.Left(x1), b0 = b.Right(x0), b1 = b.Left(x1);
                double d0 = a0 - b0, d1 = a1 - b1;
                if (d0 * d1 < 0)
                {
                    double t = d0 / (d0 - d1), xm = x0 + t * (x1 - x0), ym = a0 + t * (a1 - a0);
                    yield return new Cell(x0, xm, a0, ym, b0, ym);
                    yield return new Cell(xm, x1, ym, a1, ym, b1);
                }
                else yield return new Cell(x0, x1, a0, a1, b0, b1);
            }
        }

        /// <summary>Các khoảng x mà f(x) >= level.</summary>
        public List<(double A, double B)> RangesAtLeast(double level)
        {
            var r = new List<(double A, double B)>();
            var flat = new Pwl((MinX, level), (MaxX, level));
            foreach (var c in Cells(this, flat, MinX, MaxX))
            {
                if ((c.A0 + c.A1) / 2 < level - Tol) continue;
                if (r.Count > 0 && Math.Abs(r[^1].B - c.X0) <= Tol) r[^1] = (r[^1].A, c.X1);
                else r.Add((c.X0, c.X1));
            }
            return r;
        }
    }

    public static class Region
    {
        public const double MinThickness = 1e-4;   // 0.1 mm
        public const double MinArea = 1e-5;        // m2
        private const double MergeTol = 5e-5;

        /// <summary>
        /// Các đa giác kín nằm dưới <paramref name="up"/> và trên <paramref name="lo"/>.
        /// Hai đường cắt nhau bao nhiêu lần cũng được: giao điểm được tính chính xác.
        /// </summary>
        public static List<List<Pt>> Between(Pwl up, Pwl lo, double xa, double xb)
        {
            var result = new List<List<Pt>>();
            List<Pt> u = null, l = null;

            void Close()
            {
                if (u == null) return;
                l.Reverse();
                var poly = Clean(u.Concat(l).ToList());
                if (poly.Count >= 3 && Math.Abs(SignedArea(poly)) > MinArea) result.Add(poly);
                u = l = null;
            }

            foreach (var c in Pwl.Cells(up, lo, xa, xb))
            {
                if ((c.A0 - c.B0 + c.A1 - c.B1) / 2 <= MinThickness) { Close(); continue; }
                bool joined = u != null &&
                    Math.Min(u[^1].Y, c.A0) - Math.Max(l[^1].Y, c.B0) > MinThickness;
                if (!joined) { Close(); u = new List<Pt>(); l = new List<Pt>(); }
                u.Add(new Pt(c.X0, c.A0)); u.Add(new Pt(c.X1, c.A1));
                l.Add(new Pt(c.X0, c.B0)); l.Add(new Pt(c.X1, c.B1));
            }
            Close();
            return result;
        }

        public static double SignedArea(IReadOnlyList<Pt> p)
        {
            double s = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                s += a.X * b.Y - b.X * a.Y;
            }
            return s / 2;
        }

        private static bool Near(Pt a, Pt b) =>
            Math.Abs(a.X - b.X) < MergeTol && Math.Abs(a.Y - b.Y) < MergeTol;

        /// <summary>Bỏ điểm trùng và điểm thẳng hàng.</summary>
        private static List<Pt> Clean(List<Pt> p)
        {
            bool changed = true;
            while (changed && p.Count >= 3)
            {
                changed = false;
                for (int i = 0; i < p.Count && p.Count >= 3; i++)
                {
                    var a = p[(i + p.Count - 1) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count];
                    double cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    double len = Math.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Y - a.Y) * (c.Y - a.Y));
                    if (Near(a, b) || Math.Abs(cross) <= 1e-7 * Math.Max(len, 1e-3))
                    {
                        p.RemoveAt(i); i--; changed = true;
                    }
                }
            }
            return p;
        }
    }
}
