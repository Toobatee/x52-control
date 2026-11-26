using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace X52Control
{
    // Colours, fonts and DPI helpers shared by every control.
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(0x13, 0x15, 0x1A);
        public static readonly Color Sidebar = Color.FromArgb(0x18, 0x1B, 0x21);
        public static readonly Color Card = Color.FromArgb(0x1E, 0x22, 0x2A);
        public static readonly Color CardHover = Color.FromArgb(0x25, 0x2A, 0x34);
        public static readonly Color Field = Color.FromArgb(0x15, 0x18, 0x1E);
        public static readonly Color Border = Color.FromArgb(0x2E, 0x34, 0x40);
        public static readonly Color Grid = Color.FromArgb(0x2A, 0x2F, 0x3A);
        public static readonly Color Text = Color.FromArgb(0xE8, 0xEA, 0xEF);
        public static readonly Color Muted = Color.FromArgb(0x8D, 0x94, 0xA5);
        public static readonly Color Faint = Color.FromArgb(0x5C, 0x63, 0x73);
        public static readonly Color Accent = Color.FromArgb(0x4C, 0xC9, 0xF0);
        public static readonly Color AccentDim = Color.FromArgb(0x1F, 0x4E, 0x5E);
        public static readonly Color Amber = Color.FromArgb(0xFF, 0xB0, 0x20);
        public static readonly Color Good = Color.FromArgb(0x3D, 0xDC, 0x97);
        public static readonly Color Bad = Color.FromArgb(0xFF, 0x5C, 0x5C);
        public static readonly Color Lcd = Color.FromArgb(0x0E, 0x1A, 0x12);
        public static readonly Color LcdText = Color.FromArgb(0x9C, 0xF5, 0x9A);

        public static Font Body = new Font("Segoe UI", 9.75f);
        public static Font Small = new Font("Segoe UI", 8.5f);
        public static Font SmallBold = new Font("Segoe UI Semibold", 8.5f);
        public static Font Bold = new Font("Segoe UI Semibold", 9.75f);
        public static Font H2 = new Font("Segoe UI Semibold", 11.5f);
        public static Font H1 = new Font("Segoe UI Semibold", 17f);
        public static Font Mono = new Font("Consolas", 9.5f);
        public static Font Icons;

        public static float Scale = 1f;
        public static int S(int px) { return (int)Math.Round(px * Scale); }
        public static float Sf(float px) { return px * Scale; }

        public static void Init()
        {
            try { Native.SetProcessDPIAware(); } catch (Exception) { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
            foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
            {
                using (var f = new Font(name, 12f))
                    if (f.Name == name) { Icons = new Font(name, 12f); break; }
            }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static void DarkTitleBar(IntPtr hwnd)
        {
            int on = 1;
            try
            {
                if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref on, 4);
            }
            catch (Exception) { }
        }

        public static void Draw(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
        {
            using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var b = new SolidBrush(c))
                g.DrawString(s, f, b, r, sf);
        }
    }

    public class DBPanel : Panel
    {
        public DBPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
        }
    }

    // Rounded card with an optional title; children are laid out by the owner below ContentTop.
    public class Card : DBPanel
    {
        public string Title;
        public string Subtitle;
        public Card(string title)
        {
            Title = title;
            BackColor = Theme.Bg;
        }
        public int ContentTop { get { return string.IsNullOrEmpty(Title) ? Theme.S(14) : Theme.S(44); } }
        public Rectangle Inner { get { return new Rectangle(Theme.S(16), ContentTop, Width - Theme.S(32), Height - ContentTop - Theme.S(14)); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Sf(10)))
            using (var b = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            if (!string.IsNullOrEmpty(Title))
            {
                Theme.Draw(g, Title, Theme.H2, Theme.Text, new RectangleF(Theme.S(16), Theme.S(10), Width - Theme.S(32), Theme.S(26)));
                if (!string.IsNullOrEmpty(Subtitle))
                {
                    var tw = g.MeasureString(Title, Theme.H2).Width;
                    Theme.Draw(g, Subtitle, Theme.Small, Theme.Muted, new RectangleF(Theme.S(16) + tw + Theme.S(6), Theme.S(12), Width - tw - Theme.S(40), Theme.S(24)));
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        }
    }

    public enum ButtonKind { Primary, Secondary, Ghost, Danger }

    public class FlatButton : Control
    {
        public ButtonKind Kind = ButtonKind.Secondary;
        public string Glyph;
        bool hover, down;

        public FlatButton(string text, ButtonKind kind = ButtonKind.Secondary)
        {
            Text = text;
            Kind = kind;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = Theme.Bold;
            Size = new Size(Theme.S(110), Theme.S(32));
        }

        public int PreferredWidth
        {
            get
            {
                return TextRenderer.MeasureText(Text, Font).Width + Theme.S(32) + (Glyph != null && Theme.Icons != null ? Theme.S(22) : 0);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? (Parent is Card ? Theme.Card : Parent.BackColor) : Theme.Bg);
            Theme.Smooth(g);
            Color bg, fg, border;
            switch (Kind)
            {
                case ButtonKind.Primary: bg = Theme.Accent; fg = Color.FromArgb(0x08, 0x1C, 0x24); border = bg; break;
                case ButtonKind.Danger: bg = Color.FromArgb(0x3A, 0x1E, 0x22); fg = Theme.Bad; border = Color.FromArgb(0x5A, 0x2A, 0x30); break;
                case ButtonKind.Ghost: bg = Color.Transparent; fg = Theme.Muted; border = Color.Transparent; break;
                default: bg = Color.FromArgb(0x2A, 0x30, 0x3B); fg = Theme.Text; border = Theme.Border; break;
            }
            if (!Enabled) { bg = Theme.Mix(bg, Theme.Card, 0.6); fg = Theme.Faint; }
            else if (down) bg = Theme.Mix(bg, Color.Black, 0.2);
            else if (hover) bg = Kind == ButtonKind.Ghost ? Theme.CardHover : Theme.Mix(bg, Color.White, 0.12);
            if (Kind == ButtonKind.Ghost && hover) fg = Theme.Text;
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Sf(7)))
            {
                if (bg.A > 0) using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                if (border.A > 0) using (var p = new Pen(border)) g.DrawPath(p, path);
            }
            // GDI text here so drawing matches PreferredWidth (TextRenderer) exactly
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            Color textBg = bg.A > 0 ? bg : (Parent is Card ? Theme.Card : Theme.Bg);
            if (Glyph != null && Theme.Icons != null)
            {
                int tw = TextRenderer.MeasureText(Text, Font).Width;
                int total = tw + Theme.S(22);
                int x0 = Math.Max(0, (Width - total) / 2);
                Theme.Draw(g, Glyph, Theme.Icons, fg, new RectangleF(x0, 0, Theme.S(18), Height), StringAlignment.Center);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x0 + Theme.S(22), 0, Width - x0 - Theme.S(22), Height), fg, textBg, flags);
            }
            else TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(4), 0, Width - Theme.S(8), Height), fg, textBg, flags | TextFormatFlags.HorizontalCenter);
        }
    }

    public class Slider : Control
    {
        int min, max = 100, value;
        public Func<int, string> Format = v => v.ToString();
        public event EventHandler ValueChanged;
        public string Label;
        public Color Fill = Theme.Accent;
        bool dragging;

        public Slider(string label, int min, int max, int value)
        {
            Label = label;
            this.min = min; this.max = max; this.value = value;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Height = Theme.S(46);
            Cursor = Cursors.Hand;
        }

        public int Minimum { get { return min; } set { min = value; Invalidate(); } }
        public int Maximum { get { return max; } set { max = value; Invalidate(); } }

        public int Value
        {
            get { return value; }
            set { SetValue(value, false); }
        }

        void SetValue(int v, bool user)
        {
            v = Math.Max(min, Math.Min(max, v));
            if (v == value) return;
            value = v;
            Invalidate();
            if (user && ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        Rectangle Track { get { return new Rectangle(Theme.S(8), Theme.S(30), Width - Theme.S(16), Theme.S(6)); } }

        void FromMouse(int x)
        {
            var t = Track;
            double f = (double)(x - t.X) / Math.Max(1, t.Width);
            SetValue((int)Math.Round(min + f * (max - min)), true);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); dragging = true; FromMouse(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) FromMouse(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { SetValue(value + Math.Sign(e.Delta), true); base.OnMouseWheel(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) SetValue(value - 1, true);
            if (e.KeyCode == Keys.Right) SetValue(value + 1, true);
            base.OnKeyDown(e);
        }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent is Card ? Theme.Card : Theme.Bg);
            Theme.Smooth(g);
            Color fg = Enabled ? Theme.Text : Theme.Faint;
            Theme.Draw(g, Label, Theme.Body, Enabled ? Theme.Muted : Theme.Faint, new RectangleF(Theme.S(4), 0, Width * 0.7f, Theme.S(24)));
            Theme.Draw(g, Format(value), Theme.Bold, fg, new RectangleF(Width * 0.4f, 0, Width * 0.6f - Theme.S(4), Theme.S(24)), StringAlignment.Far);
            var t = Track;
            double f = max == min ? 0 : (double)(value - min) / (max - min);
            using (var path = Theme.Round(t, t.Height / 2f))
            using (var b = new SolidBrush(Theme.Field)) g.FillPath(b, path);
            var filled = new RectangleF(t.X, t.Y, (float)(t.Width * f), t.Height);
            if (filled.Width > 1)
                using (var path = Theme.Round(filled, t.Height / 2f))
                using (var b = new SolidBrush(Enabled ? Fill : Theme.Faint)) g.FillPath(b, path);
            float kx = (float)(t.X + t.Width * f), ky = t.Y + t.Height / 2f, kr = Theme.Sf(8);
            using (var b = new SolidBrush(Enabled ? Color.White : Theme.Faint)) g.FillEllipse(b, kx - kr, ky - kr, kr * 2, kr * 2);
            if (Focused) using (var p = new Pen(Fill, Theme.Sf(2))) g.DrawEllipse(p, kx - kr - 2, ky - kr - 2, kr * 2 + 4, kr * 2 + 4);
        }
    }

    public class Toggle : Control
    {
        bool on;
        public event EventHandler CheckedChanged;
        public string Hint;

        public Toggle(string text, bool initial)
        {
            Text = text;
            on = initial;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Height = Theme.S(30);
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on != value) { on = value; Invalidate(); } }
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            on = !on;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) OnClick(e); base.OnKeyDown(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent is Card ? Theme.Card : Theme.Bg);
            Theme.Smooth(g);
            int w = Theme.S(38), h = Theme.S(20);
            var r = new RectangleF(Width - w - Theme.S(2), (Height - h) / 2f, w, h);
            Color track = on ? (Enabled ? Theme.Accent : Theme.AccentDim) : Theme.Field;
            using (var path = Theme.Round(r, h / 2f))
            {
                using (var b = new SolidBrush(track)) g.FillPath(b, path);
                using (var p = new Pen(on ? track : Theme.Border)) g.DrawPath(p, path);
            }
            float d = h - Theme.S(6);
            float x = on ? r.Right - d - Theme.S(3) : r.X + Theme.S(3);
            using (var b = new SolidBrush(Enabled ? (on ? Color.FromArgb(0x08, 0x1C, 0x24) : Theme.Muted) : Theme.Faint))
                g.FillEllipse(b, x, r.Y + Theme.S(3), d, d);
            float textW = Width - w - Theme.S(12);
            if (string.IsNullOrEmpty(Hint))
                Theme.Draw(g, Text, Theme.Body, Enabled ? Theme.Text : Theme.Faint, new RectangleF(0, 0, textW, Height));
            else
            {
                Theme.Draw(g, Text, Theme.Body, Enabled ? Theme.Text : Theme.Faint, new RectangleF(0, 0, textW, Height * 0.55f), StringAlignment.Near, StringAlignment.Far);
                Theme.Draw(g, Hint, Theme.Small, Theme.Muted, new RectangleF(0, Height * 0.55f, textW, Height * 0.45f), StringAlignment.Near, StringAlignment.Near);
            }
            if (Focused)
                using (var p = new Pen(Theme.Mix(Theme.Accent, Theme.Card, 0.4)) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    public class Segmented : Control
    {
        public string[] Items;
        int selected;
        int hover = -1;
        public event EventHandler SelectedIndexChanged;
        public bool[] Marked; // small dot to flag items (e.g. modes with custom curves)

        public Segmented(params string[] items)
        {
            Items = items;
            Marked = new bool[items.Length];
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Height = Theme.S(34);
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set { if (value != selected) { selected = value; Invalidate(); } }
        }

        int HitTest(int x)
        {
            int i = (int)((double)x / Width * Items.Length);
            return Math.Max(0, Math.Min(Items.Length - 1, i));
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.X); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = HitTest(e.X);
            if (i != selected)
            {
                selected = i;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent is Card ? Theme.Card : Theme.Bg);
            Theme.Smooth(g);
            var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(outer, Theme.Sf(8)))
            {
                using (var b = new SolidBrush(Theme.Field)) g.FillPath(b, path);
                using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);
            }
            float w = (float)Width / Items.Length;
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new RectangleF(i * w + Theme.S(3), Theme.S(3), w - Theme.S(6), Height - Theme.S(6) - 1);
                if (i == selected || i == hover)
                    using (var path = Theme.Round(r, Theme.Sf(6)))
                    using (var b = new SolidBrush(i == selected ? Theme.AccentDim : Theme.CardHover)) g.FillPath(b, path);
                Theme.Draw(g, Items[i], i == selected ? Theme.Bold : Theme.Body, i == selected ? Theme.Accent : Theme.Muted, r, StringAlignment.Center);
                if (Marked != null && i < Marked.Length && Marked[i])
                    using (var b = new SolidBrush(Theme.Amber)) g.FillEllipse(b, r.Right - Theme.S(10), r.Y + Theme.S(5), Theme.S(5), Theme.S(5));
            }
        }
    }

    public class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Field;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ItemHeight = Theme.S(22);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.AccentDim : Theme.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
                Theme.Draw(e.Graphics, GetItemText(Items[e.Index]), Font, sel ? Theme.Text : Theme.Text,
                    new RectangleF(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height));
        }
    }

    public static class Fields
    {
        public static TextBox TextBox(string text)
        {
            return new TextBox
            {
                Text = text,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Body,
            };
        }

        public static Label Label(string text, Font font = null, Color? color = null)
        {
            return new Label
            {
                Text = text,
                Font = font ?? Theme.Body,
                ForeColor = color ?? Theme.Muted,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
            };
        }
    }
}
