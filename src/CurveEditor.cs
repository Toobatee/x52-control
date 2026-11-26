using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    // Interactive response-curve plot. Shows the exact point list that is sent to the driver,
    // a live marker for the current stick position and draggable handles in custom-points mode.
    public class CurveEditor : Control
    {
        CurveSettings curve = CurveSettings.Linear(true);
        public bool Faded;                // inherited from another mode
        public double LiveInput = -1;     // estimated physical position 0..1
        public double LiveOutput = -1;    // what the game sees 0..1
        public event EventHandler CurveChanged;
        int drag = -1, hover = -1;

        public CurveEditor()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public CurveSettings Curve
        {
            get { return curve; }
            set { curve = value ?? CurveSettings.Linear(true); drag = hover = -1; Invalidate(); }
        }

        RectangleF Plot
        {
            get
            {
                float ml = Theme.S(52), mb = Theme.S(34), mt = Theme.S(14), mr = Theme.S(16);
                float w = Width - ml - mr, h = Height - mt - mb;
                float size = Math.Max(10, Math.Min(w, h));
                return new RectangleF(ml + (w - size) / 2, mt + (h - size) / 2, size, size);
            }
        }

        PointF ToScreen(double x, double y)
        {
            var p = Plot;
            return new PointF((float)(p.X + x * p.Width), (float)(p.Bottom - y * p.Height));
        }

        void FromScreen(Point s, out double x, out double y)
        {
            var p = Plot;
            x = CurveSettings.Clamp01((s.X - p.X) / p.Width);
            y = CurveSettings.Clamp01((p.Bottom - s.Y) / p.Height);
        }

        bool Editable { get { return curve.UseCustom && !Faded && Enabled; } }

        int HandleAt(Point s)
        {
            if (!Editable) return -1;
            float r = Theme.Sf(9);
            for (int i = 0; i < curve.Custom.Count; i++)
            {
                var c = ToScreen(curve.Custom[i].X, curve.Custom[i].Y);
                if (Math.Abs(c.X - s.X) <= r && Math.Abs(c.Y - s.Y) <= r) return i;
            }
            return -1;
        }

        void Changed()
        {
            Invalidate();
            if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int h = HandleAt(e.Location);
            if (e.Button == MouseButtons.Right && h > 0 && h < curve.Custom.Count - 1)
            {
                curve.Custom.RemoveAt(h);
                hover = -1;
                Changed();
            }
            else if (e.Button == MouseButtons.Left && h >= 0) drag = h;
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (Editable && HandleAt(e.Location) < 0 && curve.Custom.Count < 24)
            {
                double x, y;
                FromScreen(e.Location, out x, out y);
                int idx = curve.Custom.FindIndex(p => p.X > x);
                if (idx > 0)
                {
                    var a = curve.Custom[idx - 1]; var b = curve.Custom[idx];
                    curve.Custom.Insert(idx, new CurvePoint(x, Math.Max(a.Y, Math.Min(b.Y, y))));
                    Changed();
                }
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag >= 0)
            {
                double x, y;
                FromScreen(e.Location, out x, out y);
                var pts = curve.Custom;
                const double gap = 0.01;
                if (drag == 0) x = 0;
                else if (drag == pts.Count - 1) x = 1;
                else x = Math.Max(pts[drag - 1].X + gap, Math.Min(pts[drag + 1].X - gap, x));
                double lo = drag > 0 ? pts[drag - 1].Y : 0, hi = drag < pts.Count - 1 ? pts[drag + 1].Y : 1;
                y = Math.Max(lo, Math.Min(hi, y));
                pts[drag].X = Math.Round(x, 4);
                pts[drag].Y = Math.Round(y, 4);
                Changed();
            }
            else
            {
                int h = HandleAt(e.Location);
                if (h != hover) { hover = h; Invalidate(); }
                Cursor = h >= 0 ? Cursors.SizeAll : Cursors.Default;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { drag = -1; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent is Card ? Theme.Card : Theme.Bg);
            Theme.Smooth(g);
            var p = Plot;
            using (var b = new SolidBrush(Theme.Field)) g.FillRectangle(b, p);

            // grid
            using (var minor = new Pen(Theme.Grid))
            using (var major = new Pen(Theme.Mix(Theme.Grid, Theme.Muted, 0.35)))
            {
                for (int i = 0; i <= 10; i++)
                {
                    float x = p.X + p.Width * i / 10f, y = p.Y + p.Height * i / 10f;
                    var pen = (i == 5 && curve.Centered) || i == 0 || i == 10 ? major : minor;
                    g.DrawLine(pen, x, p.Y, x, p.Bottom);
                    g.DrawLine(pen, p.X, y, p.Right, y);
                }
            }
            // linear reference
            using (var pen = new Pen(Theme.Faint, Theme.Sf(1)) { DashStyle = DashStyle.Dash })
                g.DrawLine(pen, ToScreen(0, 0), ToScreen(1, 1));

            // tick labels
            string[] xl = curve.Centered ? new[] { "-100", "0", "+100" } : new[] { "0", "50", "100" };
            for (int i = 0; i < 3; i++)
            {
                var sp = ToScreen(i / 2.0, 0);
                Theme.Draw(g, xl[i], Theme.Small, Theme.Muted, new RectangleF(sp.X - 30, p.Bottom + Theme.S(4), 60, Theme.S(16)), StringAlignment.Center);
                var sy = ToScreen(0, i / 2.0);
                Theme.Draw(g, xl[i], Theme.Small, Theme.Muted, new RectangleF(p.X - Theme.S(52), sy.Y - Theme.S(9), Theme.S(46), Theme.S(18)), StringAlignment.Far);
            }
            Theme.Draw(g, "physical position", Theme.Small, Theme.Faint, new RectangleF(p.X, p.Bottom + Theme.S(16), p.Width, Theme.S(16)), StringAlignment.Center);

            // curve
            var pts = curve.BuildPoints();
            var line = pts.Select(q => ToScreen(q.X, q.Y)).ToArray();
            Color col = Faded ? Theme.Mix(Theme.Accent, Theme.Field, 0.55) : Theme.Accent;
            if (line.Length >= 2)
            {
                using (var area = new GraphicsPath())
                {
                    float baseY = curve.Centered ? ToScreen(0, 0.5).Y : p.Bottom;
                    area.AddLine(line[0].X, baseY, line[0].X, line[0].Y);
                    area.AddLines(line);
                    area.AddLine(line[line.Length - 1].X, line[line.Length - 1].Y, line[line.Length - 1].X, baseY);
                    area.CloseFigure();
                    using (var b = new SolidBrush(Color.FromArgb(Faded ? 18 : 34, Theme.Accent))) g.FillPath(b, area);
                }
                using (var pen = new Pen(col, Theme.Sf(2.5f)) { LineJoin = LineJoin.Round })
                    g.DrawLines(pen, line);
            }

            // custom handles
            if (curve.UseCustom)
            {
                for (int i = 0; i < curve.Custom.Count; i++)
                {
                    var c = ToScreen(curve.Custom[i].X, curve.Custom[i].Y);
                    float r = Theme.Sf(i == hover || i == drag ? 7 : 5.5f);
                    using (var b = new SolidBrush(Faded ? Theme.Faint : (i == drag ? Theme.Amber : Color.White)))
                        g.FillEllipse(b, c.X - r, c.Y - r, r * 2, r * 2);
                    using (var pen = new Pen(Theme.Field, Theme.Sf(1.5f))) g.DrawEllipse(pen, c.X - r, c.Y - r, r * 2, r * 2);
                }
            }

            // live marker
            if (LiveInput >= 0 && LiveOutput >= 0)
            {
                var c = ToScreen(LiveInput, LiveOutput);
                using (var pen = new Pen(Color.FromArgb(120, Theme.Amber), 1) { DashStyle = DashStyle.Dot })
                {
                    g.DrawLine(pen, c.X, p.Bottom, c.X, c.Y);
                    g.DrawLine(pen, p.X, c.Y, c.X, c.Y);
                }
                float r = Theme.Sf(6);
                using (var b = new SolidBrush(Theme.Amber)) g.FillEllipse(b, c.X - r, c.Y - r, r * 2, r * 2);
                using (var pen = new Pen(Color.FromArgb(90, Theme.Amber), Theme.Sf(4))) g.DrawEllipse(pen, c.X - r - 3, c.Y - r - 3, r * 2 + 6, r * 2 + 6);
                string txt = string.Format("in {0}  →  out {1}", Pct(LiveInput), Pct(LiveOutput));
                var tr = new RectangleF(p.X + Theme.S(8), p.Y + Theme.S(6), p.Width - Theme.S(16), Theme.S(18));
                Theme.Draw(g, txt, Theme.SmallBold, Theme.Amber, tr);
            }
            using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, p.X, p.Y, p.Width, p.Height);
        }

        string Pct(double v)
        {
            if (curve.Centered) return string.Format("{0:+0;-0;0}%", (v * 2 - 1) * 100);
            return string.Format("{0:0}%", v * 100);
        }
    }
}
