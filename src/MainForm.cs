using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace X52Control
{
    class Sidebar : DBPanel
    {
        public List<Page> Pages;
        public int Selected;
        public event EventHandler SelectedChanged;
        public AppCore Core;
        int hover = -1;

        public Sidebar() { BackColor = Theme.Sidebar; }

        int NavTop { get { return Theme.S(92); } }
        int NavH { get { return Theme.S(44); } }

        int HitTest(Point p)
        {
            if (p.Y < NavTop) return -1;
            int i = (p.Y - NavTop) / NavH;
            return i < Pages.Count ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h >= 0 && h != Selected)
            {
                Selected = h;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        public static void DrawLogo(Graphics g, RectangleF r)
        {
            using (var path = Theme.Round(r, r.Width * 0.24f))
            using (var b = new LinearGradientBrush(r, Theme.Accent, Color.FromArgb(0x2B, 0x7F, 0xB8), 45f))
                g.FillPath(b, path);
            // stylised stick: base, shaft and grip
            float cx = r.X + r.Width / 2;
            using (var b = new SolidBrush(Color.FromArgb(0x0B, 0x1E, 0x28)))
            {
                g.FillRectangle(b, cx - r.Width * 0.06f, r.Y + r.Height * 0.36f, r.Width * 0.12f, r.Height * 0.36f);
                using (var grip = Theme.Round(new RectangleF(cx - r.Width * 0.16f, r.Y + r.Height * 0.16f, r.Width * 0.32f, r.Height * 0.3f), r.Width * 0.12f))
                    g.FillPath(b, grip);
                using (var bas = Theme.Round(new RectangleF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.68f, r.Width * 0.6f, r.Height * 0.16f), r.Width * 0.06f))
                    g.FillPath(b, bas);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Sidebar);
            Theme.Smooth(g);
            DrawLogo(g, new RectangleF(Theme.S(20), Theme.S(24), Theme.S(36), Theme.S(36)));
            Theme.Draw(g, "X52 Control", Theme.H2, Theme.Text, new RectangleF(Theme.S(66), Theme.S(22), Width - Theme.S(70), Theme.S(22)));
            Theme.Draw(g, "Saitek / Logitech X52", Theme.Small, Theme.Muted, new RectangleF(Theme.S(66), Theme.S(42), Width - Theme.S(70), Theme.S(20)));

            for (int i = 0; i < Pages.Count; i++)
            {
                var r = new RectangleF(Theme.S(10), NavTop + i * NavH + 2, Width - Theme.S(20), NavH - 4);
                bool sel = i == Selected;
                if (sel || i == hover)
                    using (var path = Theme.Round(r, Theme.Sf(8)))
                    using (var b = new SolidBrush(sel ? Theme.Card : Theme.Mix(Theme.Sidebar, Theme.Card, 0.6))) g.FillPath(b, path);
                if (sel) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, r.X, r.Y + Theme.S(10), Theme.S(3), r.Height - Theme.S(20));
                Color fg = sel ? Theme.Text : Theme.Muted;
                if (Theme.Icons != null)
                    Theme.Draw(g, Pages[i].Glyph, Theme.Icons, sel ? Theme.Accent : Theme.Muted, new RectangleF(r.X + Theme.S(12), r.Y, Theme.S(24), r.Height), StringAlignment.Center);
                Theme.Draw(g, Pages[i].Title, sel ? Theme.Bold : Theme.Body, fg, new RectangleF(r.X + Theme.S(44), r.Y, r.Width - Theme.S(48), r.Height));
            }

            // device status
            var box = new RectangleF(Theme.S(12), Height - Theme.S(132), Width - Theme.S(24), Theme.S(118));
            using (var path = Theme.Round(box, Theme.Sf(10)))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, path);
            bool on = Core.Connected;
            using (var b = new SolidBrush(on ? Theme.Good : Theme.Faint))
                g.FillEllipse(b, box.X + Theme.S(14), box.Y + Theme.S(18), Theme.S(9), Theme.S(9));
            Theme.Draw(g, on ? Core.Model : "No X52 found", Theme.Bold, Theme.Text, new RectangleF(box.X + Theme.S(30), box.Y + Theme.S(10), box.Width - Theme.S(36), Theme.S(24)));
            string l2 = on ? "Driver " + Core.DriverVersion : "Plug in the stick.";
            string l3 = on ? (Core.Shift != null ? Core.Shift.Name : "Mode: move a control") : "Needs Logitech's X52 driver.";
            string l4 = on ? (Core.AppliedOk ? "Profile loaded in driver" : "Profile not loaded") : "";
            Theme.Draw(g, l2, Theme.Small, Theme.Muted, new RectangleF(box.X + Theme.S(14), box.Y + Theme.S(38), box.Width - Theme.S(20), Theme.S(18)));
            Theme.Draw(g, l3, on ? Theme.SmallBold : Theme.Small, on ? Theme.Accent : Theme.Muted, new RectangleF(box.X + Theme.S(14), box.Y + Theme.S(58), box.Width - Theme.S(20), Theme.S(18)));
            Theme.Draw(g, l4, Theme.Small, Core.AppliedOk ? Theme.Good : Theme.Amber, new RectangleF(box.X + Theme.S(14), box.Y + Theme.S(80), box.Width - Theme.S(20), Theme.S(18)));
        }
    }

    class Header : DBPanel
    {
        public string Title = "", Subtitle = "";
        public int TextRight;
        public Header() { BackColor = Theme.Bg; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Smooth(g);
            float w = (TextRight > 0 ? TextRight : Width) - Theme.S(36);
            Theme.Draw(g, Title, Theme.H1, Theme.Text, new RectangleF(Theme.S(24), Theme.S(14), w, Theme.S(36)));
            Theme.Draw(g, Subtitle, Theme.Body, Theme.Muted, new RectangleF(Theme.S(26), Theme.S(48), w, Theme.S(22)));
        }
    }

    public class MainForm : Form
    {
        readonly AppCore core;
        readonly Sidebar sidebar = new Sidebar();
        readonly Header header = new Header();
        readonly DBPanel host = new DBPanel();
        readonly List<Page> pages = new List<Page>();
        readonly DarkCombo profileBox = new DarkCombo();
        readonly FlatButton save = new FlatButton("Save", ButtonKind.Primary), revert = new FlatButton("Revert", ButtonKind.Ghost);
        readonly Timer timer = new Timer { Interval = 33 };
        readonly NotifyIcon tray = new NotifyIcon();
        int seenVersion = -1;
        bool seenDirty;
        bool exiting, syncingCombo;
        public static readonly int ShowMessage = RegisterWindowMessage("X52Control.Show");

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string msg);

        public MainForm(AppCore core, bool startHidden)
        {
            this.core = core;
            Text = "X52 Control";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.S(1240), Theme.S(800));
            MinimumSize = new Size(Theme.S(1060), Theme.S(720));
            Icon = AppIcon.Make(32);

            pages.Add(new LivePage(core));
            pages.Add(new CurvesPage(core));
            pages.Add(new DisplayPage(core));
            pages.Add(new MousePage(core));
            pages.Add(new ProfilesPage(core));
            pages.Add(new SettingsPage(core));

            sidebar.Pages = pages;
            sidebar.Core = core;
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = Theme.S(220);
            sidebar.SelectedChanged += delegate { ShowPage(sidebar.Selected); };

            header.Dock = DockStyle.Top;
            header.Height = Theme.S(84);
            header.Controls.AddRange(new Control[] { profileBox, save, revert });
            header.Resize += delegate { LayoutHeader(); };
            profileBox.SelectedIndexChanged += delegate { OnProfileBox(); };
            save.Click += delegate { core.Save(); };
            revert.Click += delegate { core.Revert(); ProfileReplaced(); };

            host.Dock = DockStyle.Fill;
            host.Padding = new Padding(Theme.S(24), Theme.S(4), Theme.S(24), Theme.S(24));
            foreach (var p in pages) { p.Dock = DockStyle.Fill; p.Visible = false; host.Controls.Add(p); }

            Controls.Add(host);
            Controls.Add(header);
            Controls.Add(sidebar);
            ShowPage(0);
            FillProfileBox();

            timer.Tick += delegate { OnTick(); };
            timer.Start();

            tray.Icon = AppIcon.Make(16);
            tray.Text = "X52 Control";
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowFromTray(); };
            tray.ContextMenuStrip = BuildTrayMenu();
            if (startHidden)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Load += delegate { Hide(); WindowState = FormWindowState.Normal; ShowInTaskbar = true; };
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ShowMessage) ShowFromTray();
            base.WndProc(ref m);
        }

        ContextMenuStrip BuildTrayMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Opening += delegate
            {
                menu.Items.Clear();
                menu.Items.Add("Open X52 Control", null, delegate { ShowFromTray(); }).Font = Theme.Bold;
                menu.Items.Add(new ToolStripSeparator());
                foreach (var p in core.Profiles)
                {
                    string name = p.Name;
                    var it = new ToolStripMenuItem(name) { Checked = name == core.Current.Name };
                    it.Click += delegate
                    {
                        if (core.Dirty && MessageBox.Show("Discard unsaved changes to \"" + core.Current.Name + "\"?", "X52 Control", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                        core.Switch(name);
                        ProfileReplaced();
                    };
                    menu.Items.Add(it);
                }
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Exit", null, delegate { ExitApp(); });
            };
            menu.Items.Add("…");
            return menu;
        }

        void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        void ExitApp()
        {
            if (core.Dirty)
            {
                var r = MessageBox.Show(this, "Save changes to \"" + core.Current.Name + "\" before exiting?", "X52 Control", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) core.Save();
            }
            exiting = true;
            tray.Visible = false;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing && core.Settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(2500, "X52 Control is still running", "Your curves and MFD stay active. Right-click the tray icon to exit.", ToolTipIcon.Info);
                return;
            }
            if (!exiting && core.Dirty)
            {
                var r = MessageBox.Show(this, "Save changes to \"" + core.Current.Name + "\" before exiting?", "X52 Control", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.Yes) core.Save();
            }
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
            header.Title = pages[i].Title;
            header.Subtitle = pages[i].Subtitle;
            header.Invalidate();
            sidebar.Selected = i;
            sidebar.Invalidate();
        }

        public void SelectPage(int i) { ShowPage(i); }
        public CurvesPage Curves { get { return (CurvesPage)pages[1]; } }
        public int PageCount { get { return pages.Count; } }

        public void Quit()
        {
            exiting = true;
            tray.Visible = false;
            Close();
        }

        void LayoutHeader()
        {
            int h = Theme.S(34), y = Theme.S(24);
            int right = header.Width - Theme.S(24);
            save.SetBounds(right - Theme.S(90), y, Theme.S(90), h);
            revert.SetBounds(save.Left - Theme.S(86), y, Theme.S(80), h);
            profileBox.SetBounds(revert.Left - Theme.S(230), y + Theme.S(4), Theme.S(220), h);
            header.TextRight = profileBox.Left;
            header.Invalidate();
        }

        void FillProfileBox()
        {
            syncingCombo = true;
            profileBox.Items.Clear();
            foreach (var p in core.Profiles) profileBox.Items.Add(p.Name);
            profileBox.SelectedItem = core.Current.Name;
            syncingCombo = false;
        }

        void OnProfileBox()
        {
            if (syncingCombo || profileBox.SelectedItem == null) return;
            string name = (string)profileBox.SelectedItem;
            if (name == core.Current.Name) return;
            if (core.Dirty)
            {
                var r = MessageBox.Show(this, "Save changes to \"" + core.Current.Name + "\" first?", "X52 Control", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { FillProfileBox(); return; }
                if (r == DialogResult.Yes) core.Save();
            }
            core.Switch(name);
            ProfileReplaced();
        }

        public void ProfileReplaced()
        {
            FillProfileBox();
            foreach (var p in pages) p.Reload();
        }

        DateTime warnedRefusal = DateTime.MinValue;
        void OnTick()
        {
            var refused = core.UsbRefusedAt;
            if (refused > warnedRefusal && (refused - warnedRefusal).TotalMinutes > 10)
            {
                warnedRefusal = refused;
                tray.ShowBalloonTip(6000, "X52 hiccup", "The throttle briefly refused a command. If the stick now feels off-centre, let go of it and unplug/replug the X52.", ToolTipIcon.Warning);
            }
            if (!Visible) return;
            var input = core.Input;
            foreach (var p in pages) if (p.Visible) p.Tick(input);
            if (core.StateVersion != seenVersion || core.Dirty != seenDirty)
            {
                seenVersion = core.StateVersion;
                seenDirty = core.Dirty;
                save.Enabled = core.Dirty;
                revert.Visible = core.Dirty;
                save.Text = core.Dirty ? "Save" : "Saved";
                sidebar.Invalidate();
                if (profileBox.Items.Count != core.Profiles.Count) FillProfileBox();
                tray.Text = "X52 Control - " + core.Current.Name + (core.Connected ? "" : " (stick not connected)");
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tray.Dispose(); }
            base.Dispose(disposing);
        }
    }

    static class AppIcon
    {
        public static Icon Make(int size)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    Sidebar.DrawLogo(g, new RectangleF(0, 0, size - 0.5f, size - 0.5f));
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
