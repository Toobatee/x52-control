using System;
using System.Collections.Generic;
using System.Linq;

namespace X52Control
{
    public class CurvePoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public CurvePoint() { }
        public CurvePoint(double x, double y) { X = x; Y = y; }
    }

    // Response curve for one axis. Everything is in normalised units: input and output 0..1, centre 0.5.
    // The driver only understands monotonic piecewise-linear "points" envelopes, so every shape is
    // ultimately sampled into a point list (see BuildPoints).
    public class CurveSettings
    {
        public bool Centered { get; set; }
        public double DeadCenter { get; set; }  // centred axes: fraction of each half that outputs centre
        public double DeadLow { get; set; }     // full-range axes: fraction at the low end that outputs 0
        public double DeadHigh { get; set; }    // fraction at the high end (or outer edge for centred axes) that outputs full
        public double Curvature { get; set; }   // -1..1; >0 softens the start (classic "expo"), <0 makes it more sensitive
        public double MaxOutput { get; set; }   // 0.1..1 output limit
        public bool UseCustom { get; set; }
        public List<CurvePoint> Custom { get; set; }

        public CurveSettings()
        {
            MaxOutput = 1;
            Custom = new List<CurvePoint>();
        }

        public static CurveSettings Linear(bool centered)
        {
            return new CurveSettings { Centered = centered };
        }

        public CurveSettings Clone()
        {
            var c = (CurveSettings)MemberwiseClone();
            c.Custom = Custom.Select(p => new CurvePoint(p.X, p.Y)).ToList();
            return c;
        }

        public bool IsLinear
        {
            get
            {
                if (UseCustom) return Custom.Count == 2 && Custom[0].X == 0 && Custom[0].Y == 0 && Custom[1].X == 1 && Custom[1].Y == 1;
                return DeadCenter == 0 && DeadLow == 0 && DeadHigh == 0 && Curvature == 0 && MaxOutput >= 1;
            }
        }

        public static double Shape(double s, double k)
        {
            if (s <= 0) return 0;
            if (s >= 1) return 1;
            if (k >= 0) return (1 - k) * s + k * s * s * s;
            double m = -k, r = 1 - s;
            return (1 - m) * s + m * (1 - r * r * r);
        }

        // Exact (unsampled) parametric curve.
        public double EvalParametric(double u)
        {
            u = Clamp01(u);
            if (Centered)
            {
                double t = 2 * u - 1, a = Math.Abs(t);
                double lo = DeadCenter, hi = 1 - DeadHigh;
                double f;
                if (a <= lo) f = 0;
                else if (a >= hi || hi <= lo) f = 1;
                else f = Shape((a - lo) / (hi - lo), Curvature);
                return (Math.Sign(t) * f * MaxOutput + 1) / 2;
            }
            else
            {
                double lo = DeadLow, hi = 1 - DeadHigh;
                double f;
                if (u <= lo) f = 0;
                else if (u >= hi || hi <= lo) f = 1;
                else f = Shape((u - lo) / (hi - lo), Curvature);
                return f * MaxOutput;
            }
        }

        // Point list sent to the driver (and used for preview so what you see is what you get).
        public List<CurvePoint> BuildPoints()
        {
            if (UseCustom) return Normalise(Custom);
            var xs = new SortedSet<double> { 0, 1 };
            const int steps = 16;
            if (Centered)
            {
                double lo = DeadCenter, hi = 1 - DeadHigh;
                foreach (int sign in new[] { -1, 1 })
                {
                    for (int i = 0; i <= steps; i++)
                    {
                        double a = lo + (hi - lo) * i / steps;
                        xs.Add(Clamp01((sign * a + 1) / 2));
                    }
                }
                xs.Add(0.5);
            }
            else
            {
                double lo = DeadLow, hi = 1 - DeadHigh;
                for (int i = 0; i <= steps * 2; i++) xs.Add(Clamp01(lo + (hi - lo) * i / (steps * 2)));
            }
            return Normalise(xs.Select(x => new CurvePoint(x, EvalParametric(x))).ToList());
        }

        // Sorted, strictly increasing X, non-decreasing Y, endpoints at 0 and 1, de-duplicated at driver resolution.
        public static List<CurvePoint> Normalise(List<CurvePoint> pts)
        {
            var src = pts.Select(p => new CurvePoint(Clamp01(p.X), Clamp01(p.Y))).OrderBy(p => p.X).ToList();
            if (src.Count == 0) src.Add(new CurvePoint(0, 0));
            if (src[0].X > 0) src.Insert(0, new CurvePoint(0, src[0].Y));
            if (src[src.Count - 1].X < 1) src.Add(new CurvePoint(1, src[src.Count - 1].Y));
            var res = new List<CurvePoint>();
            int lastX = -1;
            double lastY = 0;
            foreach (var p in src)
            {
                int x16 = To16(p.X);
                if (x16 <= lastX) continue;
                double y = Math.Max(p.Y, lastY);
                res.Add(new CurvePoint(x16 / 65535.0, y));
                lastX = x16;
                lastY = y;
            }
            return res;
        }

        public static double Eval(List<CurvePoint> pts, double u)
        {
            u = Clamp01(u);
            for (int i = 1; i < pts.Count; i++)
            {
                if (u <= pts[i].X)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    double span = b.X - a.X;
                    return span <= 0 ? b.Y : a.Y + (b.Y - a.Y) * (u - a.X) / span;
                }
            }
            return pts[pts.Count - 1].Y;
        }

        // Best guess of the physical position from the driver's (curved) output.
        // Inside a flat segment (deadzone) we return its midpoint.
        public static double Invert(List<CurvePoint> pts, double y)
        {
            y = Clamp01(y);
            const double eps = 1.0 / 2048;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                if (Math.Abs(pts[i].Y - a.Y) >= 1e-9 || Math.Abs(y - a.Y) > eps) continue;
                int j = i;
                while (j + 1 < pts.Count && Math.Abs(pts[j + 1].Y - a.Y) < 1e-9) j++;
                return (a.X + pts[j].X) / 2; // middle of the whole flat run
            }
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                if (Math.Abs(b.Y - a.Y) < 1e-9) continue;
                if (y >= a.Y - eps && y <= b.Y + eps)
                    return Clamp01(a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y));
            }
            return y <= pts[0].Y ? 0 : 1;
        }

        public static int To16(double v) { return (int)Math.Round(Clamp01(v) * 65535); }
        public static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }
}
