using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace X52Control
{
    public abstract class Visual : Control
    {
        protected Visual()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected Color Back { get { return Parent is Card ? Theme.Card : Theme.Bg; } }
    }

    // Two-axis position box (stick, ministick).
    public class StickView : Visual
    {
        public double X = 0.5, Y = 0.5;
        public string Caption;
        public bool HasValue;
        readonly Queue<PointF> trail = new Queue<PointF>();

        public void SetValue(double x, double y)
        {
            HasValue = x >= 0 && y >= 0;
            if (HasValue && (Math.Abs(x - X) > 0.002 || Math.Abs(y - Y) > 0.002))
            {
                trail.Enqueue(new PointF((float)x, (float)y));
                while (trail.Count > 24) trail.Dequeue();
            }
            X = x; Y = y;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            float size = Math.Min(Width, Height - Theme.S(22));
            var r = new RectangleF((Width - size) / 2, 0, size, size);
            using (var path = Theme.Round(r, Theme.Sf(8)))
            using (var b = new SolidBrush(Theme.Field)) g.FillPath(b, path);
            using (var pen = new Pen(Theme.Grid))
            {
                for (int i = 1; i < 4; i++)
                {
                    g.DrawLine(pen, r.X + r.Width * i / 4, r.Y + 4, r.X + r.Width * i / 4, r.Bottom - 4);
                    g.DrawLine(pen, r.X + 4, r.Y + r.Height * i / 4, r.Right - 4, r.Y + r.Height * i / 4);
                }
            }
            using (var pen = new Pen(Theme.Mix(Theme.Grid, Theme.Muted, 0.4)))
            {
                g.DrawLine(pen, r.X + r.Width / 2, r.Y, r.X + r.Width / 2, r.Bottom);
                g.DrawLine(pen, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2);
            }
            if (HasValue)
            {
                int i = 0, n = trail.Count;
                foreach (var t in trail)
                {
                    float rr = Theme.Sf(2.5f);
                    using (var b = new SolidBrush(Color.FromArgb(20 + 100 * i / Math.Max(1, n), Theme.Accent)))
                        g.FillEllipse(b, r.X + t.X * r.Width - rr, r.Y + t.Y * r.Height - rr, rr * 2, rr * 2);
                    i++;
                }
                float px = (float)(r.X + X * r.Width), py = (float)(r.Y + Y * r.Height), d = Theme.Sf(7);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, px - d, py - d, d * 2, d * 2);
                using (var pen = new Pen(Color.FromArgb(80, Theme.Accent), Theme.Sf(5))) g.DrawEllipse(pen, px - d - 3, py - d - 3, d * 2 + 6, d * 2 + 6);
            }
            string val = HasValue ? string.Format("{0:+0;-0;0}  {1:+0;-0;0}", (X * 2 - 1) * 100, (1 - Y * 2) * 100) : "—";
            float capW = Math.Min(r.Width * 0.5f, g.MeasureString(Caption ?? "", Theme.Small).Width + 2);
            Theme.Draw(g, Caption, Theme.Small, Theme.Muted, new RectangleF(r.X, r.Bottom + 2, capW, Theme.S(20)));
            Theme.Draw(g, val, Theme.SmallBold, Theme.Text, new RectangleF(r.X + capW, r.Bottom + 2, r.Width - capW, Theme.S(20)), StringAlignment.Far);
        }
    }

    // Single axis gauge.
    public class AxisBar : Visual
    {
        public double Value = -1;
        public bool Centered;
        public bool Vertical;
        public string Caption;

        public void SetValue(double v) { if (Math.Abs(v - Value) > 0.0005) { Value = v; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            string val = Value < 0 ? "—" : Centered ? string.Format("{0:+0;-0;0}%", (Value * 2 - 1) * 100) : string.Format("{0:0}%", Value * 100);
            if (Vertical)
            {
                float bw = Math.Min(Theme.S(28), Width - 8);
                var r = new RectangleF((Width - bw) / 2, Theme.S(20), bw, Height - Theme.S(44));
                Theme.Draw(g, val, Theme.SmallBold, Theme.Text, new RectangleF(0, 0, Width, Theme.S(18)), StringAlignment.Center);
                Theme.Draw(g, Caption, Theme.Small, Theme.Muted, new RectangleF(0, Height - Theme.S(20), Width, Theme.S(20)), StringAlignment.Center);
                using (var path = Theme.Round(r, Theme.Sf(6)))
                using (var b = new SolidBrush(Theme.Field)) g.FillPath(b, path);
                if (Value >= 0)
                {
                    float y0 = Centered ? r.Y + r.Height / 2 : r.Bottom;
                    float y1 = (float)(r.Bottom - Value * r.Height);
                    var fill = RectangleF.FromLTRB(r.X + 3, Math.Min(y0, y1), r.Right - 3, Math.Max(y0, y1));
                    if (fill.Height > 0.5f) using (var path = Theme.Round(fill, Theme.Sf(4))) using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, path);
                    using (var pen = new Pen(Color.White, Theme.Sf(2))) g.DrawLine(pen, r.X + 2, y1, r.Right - 2, y1);
                }
            }
            else
            {
                Theme.Draw(g, Caption, Theme.Small, Theme.Muted, new RectangleF(0, 0, Width / 2f, Theme.S(18)));
                Theme.Draw(g, val, Theme.SmallBold, Theme.Text, new RectangleF(Width / 2f, 0, Width / 2f, Theme.S(18)), StringAlignment.Far);
                var r = new RectangleF(0, Theme.S(22), Width, Math.Min(Theme.S(14), Height - Theme.S(22)));
                using (var path = Theme.Round(r, r.Height / 2))
                using (var b = new SolidBrush(Theme.Field)) g.FillPath(b, path);
                if (Value >= 0)
                {
                    float x0 = Centered ? r.X + r.Width / 2 : r.X;
                    float x1 = (float)(r.X + Value * r.Width);
                    var fill = RectangleF.FromLTRB(Math.Min(x0, x1), r.Y + 2, Math.Max(x0, x1), r.Bottom - 2);
                    if (fill.Width > 0.5f) using (var path = Theme.Round(fill, fill.Height / 2)) using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, path);
                    using (var pen = new Pen(Color.White, Theme.Sf(2))) g.DrawLine(pen, x1, r.Y + 1, x1, r.Bottom - 1);
                }
                if (Centered) using (var pen = new Pen(Theme.Muted)) g.DrawLine(pen, r.X + r.Width / 2, r.Y - 2, r.X + r.Width / 2, r.Bottom + 2);
            }
        }
    }

    // 8-way hat indicator. Direction 0..7 clockwise from up, -1 centred.
    public class HatView : Visual
    {
        public int Direction = -1;
        public string Caption;
        public void SetValue(int d) { if (d != Direction) { Direction = d; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            float size = Math.Min(Width, Height - Theme.S(20));
            var r = new RectangleF((Width - size) / 2, 0, size, size);
            using (var b = new SolidBrush(Theme.Field)) g.FillEllipse(b, r);
            var c = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2);
            for (int i = 0; i < 8; i++)
            {
                double a = (i * 45 - 90) * Math.PI / 180;
                float rad = r.Width * 0.34f, d = Theme.Sf(i % 2 == 0 ? 5 : 3.5f);
                var p = new PointF(c.X + (float)Math.Cos(a) * rad, c.Y + (float)Math.Sin(a) * rad);
                using (var b = new SolidBrush(i == Direction ? Theme.Amber : Theme.Grid))
                    g.FillEllipse(b, p.X - d, p.Y - d, d * 2, d * 2);
            }
            using (var b = new SolidBrush(Direction < 0 ? Theme.Accent : Theme.Faint))
                g.FillEllipse(b, c.X - Theme.Sf(4), c.Y - Theme.Sf(4), Theme.Sf(8), Theme.Sf(8));
            Theme.Draw(g, Caption, Theme.Small, Theme.Muted, new RectangleF(0, r.Bottom + 2, Width, Theme.S(18)), StringAlignment.Center);
        }
    }

    // Grid of named button chips that light up when pressed.
    public class ButtonGrid : Visual
    {
        public readonly List<int> Ids = new List<int>();
        public HashSet<int> Pressed = new HashSet<int>();
        public HashSet<int> Consumed = new HashSet<int>(); // used by the driver as shift selectors

        public void SetPressed(HashSet<int> p)
        {
            if (p.SetEquals(Pressed)) return;
            Pressed = new HashSet<int>(p);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            int cols = Math.Max(1, Width / Theme.S(118));
            float cw = (float)Width / cols, ch = Theme.S(30);
            for (int i = 0; i < Ids.Count; i++)
            {
                int id = Ids[i];
                var r = new RectangleF((i % cols) * cw + 2, (i / cols) * (ch + Theme.S(6)), cw - Theme.S(8), ch);
                bool on = Pressed.Contains(id);
                bool used = Consumed.Contains(id);
                using (var path = Theme.Round(r, Theme.Sf(6)))
                {
                    using (var b = new SolidBrush(on ? Theme.AccentDim : Theme.Field)) g.FillPath(b, path);
                    using (var pen = new Pen(on ? Theme.Accent : Theme.Border)) g.DrawPath(pen, path);
                }
                Theme.Draw(g, id.ToString(), Theme.SmallBold, on ? Theme.Accent : Theme.Faint, new RectangleF(r.X + Theme.S(6), r.Y, Theme.S(22), r.Height));
                Theme.Draw(g, X52Layout.ButtonNames[id], Theme.Small, on ? Theme.Text : (used ? Theme.Faint : Theme.Muted),
                    new RectangleF(r.X + Theme.S(28), r.Y, r.Width - Theme.S(30), r.Height));
            }
        }

        public int PreferredHeight(int width)
        {
            int cols = Math.Max(1, width / Theme.S(118));
            int rows = (Ids.Count + cols - 1) / cols;
            return rows * (Theme.S(30) + Theme.S(6));
        }
    }

    // Simulated MFD (3 x 16 characters).
    public class MfdPreview : Visual
    {
        public string[] Lines = { "", "", "" };
        public int Brightness = 80;
        public bool Shift;

        public void SetLines(string[] lines)
        {
            Lines = lines;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            var outer = new RectangleF(1, 1, Width - 2, Height - 2);
            using (var path = Theme.Round(outer, Theme.Sf(12)))
            using (var b = new SolidBrush(Color.FromArgb(0x0B, 0x0D, 0x10))) g.FillPath(b, path);
            var screen = RectangleF.Inflate(outer, -Theme.S(14), -Theme.S(14));
            double lum = 0.25 + 0.75 * Brightness / 100.0;
            var bg = Theme.Mix(Color.FromArgb(0x06, 0x0C, 0x08), Color.FromArgb(0x1A, 0x3A, 0x22), lum);
            using (var path = Theme.Round(screen, Theme.Sf(6)))
            {
                using (var b = new LinearGradientBrush(screen, Theme.Mix(bg, Color.White, 0.04), bg, LinearGradientMode.Vertical)) g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb(0x2A, 0x33, 0x2C))) g.DrawPath(pen, path);
            }
            float cellW = screen.Width / 17f, cellH = screen.Height / 3.6f;
            float fontPx = Math.Min(cellW * 1.45f, cellH * 0.78f);
            using (var f = new Font("Consolas", fontPx, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var ghost = new SolidBrush(Color.FromArgb(18, Theme.LcdText)))
            using (var lit = new SolidBrush(Theme.Mix(Color.FromArgb(0x50, 0x80, 0x52), Theme.LcdText, lum)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                float x0 = screen.X + cellW / 2, y0 = screen.Y + (screen.Height - cellH * 3) / 2;
                for (int line = 0; line < 3; line++)
                {
                    string s = MfdText.Fit(line < Lines.Length ? Lines[line] : "");
                    for (int i = 0; i < 16; i++)
                    {
                        var cell = new RectangleF(x0 + i * cellW, y0 + line * cellH, cellW, cellH);
                        using (var path = Theme.Round(RectangleF.Inflate(cell, -1, -2), 2)) g.FillPath(ghost, path);
                        g.DrawString(s[i].ToString(), f, lit, cell, sf);
                    }
                }
            }
            if (Shift)
                Theme.Draw(g, "SHIFT", Theme.SmallBold, Theme.Amber, new RectangleF(screen.Right - Theme.S(60), screen.Bottom - Theme.S(18), Theme.S(56), Theme.S(16)), StringAlignment.Far);
        }
    }
}
