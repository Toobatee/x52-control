using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    public class DisplayPage : Page
    {
        public override string Title { get { return "Display"; } }
        public override string Subtitle { get { return "The throttle's MFD, backlight and clocks"; } }
        public override string Glyph { get { return ""; } }

        readonly Card mfdCard = new Card("MFD text") { Subtitle = "3 lines × 16 characters, updated live" };
        readonly Card lightCard = new Card("Brightness"), clockCard = new Card("Clock & date");
        readonly MfdPreview preview = new MfdPreview();
        readonly TextBox[] lines = new TextBox[3];
        readonly DarkCombo[] aligns = new DarkCombo[3];
        readonly FlowLayoutPanel tokens = new FlowLayoutPanel { BackColor = Theme.Card };
        readonly Hint tokenHint = new Hint("Click a token to insert it into the line you're editing. Text and tokens can be mixed, e.g. \"THR {throttle}\".");
        readonly DarkCombo presets = new DarkCombo();
        readonly Slider mfdLight = new Slider("MFD backlight", 0, 100, 80), ledLight = new Slider("Button LEDs", 0, 100, 80);
        readonly Toggle shiftInd = new Toggle("Show SHIFT while pinkie is held", true);
        readonly Toggle sync = new Toggle("Keep clock synced to this PC", true), h24 = new Toggle("24-hour clock", true);
        readonly DarkCombo zone2 = new DarkCombo(), zone3 = new DarkCombo(), dateFmt = new DarkCombo();
        readonly Toggle h24_2 = new Toggle("24h", true), h24_3 = new Toggle("24h", true);
        readonly Label zone2Label = Fields.Label("Clock 2"), zone3Label = Fields.Label("Clock 3"), dateLabel = Fields.Label("Date format");
        readonly FlatButton syncNow = new FlatButton("Sync now");
        TextBox lastFocused;
        bool loading;

        static readonly string[][] Presets =
        {
            new[] { "Status", "{profile}", "{mode}{pinkie}", "THR {throttle}" },
            new[] { "Clock", "{day} {date}", "{sec}", "{mode}{pinkie}" },
            new[] { "Throttle bar", "THROTTLE {throttle}", "{bar}", "{mode}{pinkie}" },
            new[] { "Axes", "X{x} Y{y}", "TW {twist}", "R1 {rot1} R2 {rot2}" },
            new[] { "Blank", "", "", "" },
        };

        public DisplayPage(AppCore core) : base(core)
        {
            mfdCard.Controls.Add(preview);
            for (int i = 0; i < 3; i++)
            {
                var tb = Fields.TextBox("");
                tb.Font = new Font("Consolas", 11f);
                tb.MaxLength = 64;
                int line = i;
                tb.TextChanged += delegate { if (!loading) { Core.Current.Display.Lines[line] = tb.Text; Changed(false); } };
                tb.Enter += delegate { lastFocused = tb; };
                lines[i] = tb;
                var al = new DarkCombo();
                al.Items.AddRange(new object[] { "Left", "Center", "Right" });
                al.SelectedIndexChanged += delegate { if (!loading) { Core.Current.Display.Align[line] = al.SelectedIndex; Changed(false); } };
                aligns[i] = al;
                mfdCard.Controls.Add(tb);
                mfdCard.Controls.Add(al);
            }
            foreach (var t in AppCore.Tokens)
            {
                var b = new FlatButton(t) { Font = Theme.Small };
                b.Width = b.PreferredWidth - S(6);
                b.Height = S(26);
                b.Margin = new Padding(0, 0, S(6), S(6));
                string tok = t;
                b.Click += delegate { Insert(tok); };
                tokens.Controls.Add(b);
            }
            presets.Items.Add("Presets…");
            foreach (var p in Presets) presets.Items.Add(p[0]);
            presets.SelectedIndex = 0;
            presets.SelectedIndexChanged += delegate
            {
                if (loading || presets.SelectedIndex <= 0) return;
                var p = Presets[presets.SelectedIndex - 1];
                for (int i = 0; i < 3; i++) Core.Current.Display.Lines[i] = p[i + 1];
                Changed(false);
                Reload();
            };
            mfdCard.Controls.AddRange(new Control[] { tokens, tokenHint, presets });

            lightCard.Controls.AddRange(new Control[] { mfdLight, ledLight, shiftInd });
            foreach (var s in new[] { mfdLight, ledLight }) s.Format = v => v + "%";
            mfdLight.ValueChanged += delegate { Core.Current.Display.MfdBrightness = mfdLight.Value; preview.Brightness = mfdLight.Value; preview.Invalidate(); Changed(false); Core.ApplyBrightness(); };
            ledLight.ValueChanged += delegate { Core.Current.Display.LedBrightness = ledLight.Value; Changed(false); Core.ApplyBrightness(); };
            shiftInd.CheckedChanged += delegate { Core.Current.Display.ShiftOnPinkie = shiftInd.Checked; Changed(false); };

            foreach (var z in new[] { zone2, zone3 })
            {
                z.DropDownWidth = S(380);
                foreach (var tz in TimeZoneInfo.GetSystemTimeZones()) z.Items.Add(new ZoneItem(tz));
            }
            dateFmt.Items.AddRange(new object[] { "DD MM YY", "MM DD YY", "YY MM DD" });
            foreach (var l in new[] { zone2Label, zone3Label, dateLabel }) l.BackColor = Theme.Card;
            clockCard.Controls.AddRange(new Control[] { sync, h24, zone2Label, zone2, h24_2, zone3Label, zone3, h24_3, dateLabel, dateFmt, syncNow });
            sync.CheckedChanged += delegate { Core.Current.Display.SyncClock = sync.Checked; ClockChanged(); };
            h24.CheckedChanged += delegate { Core.Current.Display.Clock24 = h24.Checked; ClockChanged(); };
            h24_2.CheckedChanged += delegate { Core.Current.Display.Clock2_24 = h24_2.Checked; ClockChanged(); };
            h24_3.CheckedChanged += delegate { Core.Current.Display.Clock3_24 = h24_3.Checked; ClockChanged(); };
            zone2.SelectedIndexChanged += delegate { if (!loading && zone2.SelectedItem != null) { Core.Current.Display.Clock2Zone = ((ZoneItem)zone2.SelectedItem).Id; ClockChanged(); } };
            zone3.SelectedIndexChanged += delegate { if (!loading && zone3.SelectedItem != null) { Core.Current.Display.Clock3Zone = ((ZoneItem)zone3.SelectedItem).Id; ClockChanged(); } };
            dateFmt.SelectedIndexChanged += delegate { if (!loading) { Core.Current.Display.DateFormat = new[] { "DDMMYY", "MMDDYY", "YYMMDD" }[dateFmt.SelectedIndex]; ClockChanged(); } };
            syncNow.Click += delegate { Core.SyncClockNow(); };

            Controls.AddRange(new Control[] { mfdCard, lightCard, clockCard });
            mfdCard.Resize += delegate { LayoutMfd(); };
            lightCard.Resize += delegate { new Stacker(lightCard).Add(mfdLight, S(46)).Add(ledLight, S(46)).Skip(S(4)).Add(shiftInd, S(30)); };
            clockCard.Resize += delegate { LayoutClock(); };
            Reload();
        }

        class ZoneItem
        {
            public readonly string Id, Label;
            public ZoneItem(TimeZoneInfo tz) { Id = tz.Id; Label = tz.DisplayName; }
            public override string ToString() { return Label; }
        }

        void Changed(bool driver)
        {
            if (loading) return;
            Core.Edited(driver);
        }

        void ClockChanged()
        {
            if (loading) return;
            Core.Edited(false);
            Core.SyncClockNow();
        }

        void Insert(string token)
        {
            var tb = lastFocused ?? lines[0];
            int at = tb.SelectionStart;
            tb.Text = tb.Text.Substring(0, at) + token + tb.Text.Substring(at + tb.SelectionLength);
            tb.SelectionStart = at + token.Length;
            tb.Focus();
        }

        protected override void DoLayout()
        {
            int rightW = S(360);
            int leftW = Width - rightW - Gap;
            mfdCard.SetBounds(0, 0, leftW, Height);
            lightCard.SetBounds(leftW + Gap, 0, rightW, S(204));
            clockCard.SetBounds(leftW + Gap, S(204) + Gap, rightW, Height - S(204) - Gap);
        }

        void LayoutMfd()
        {
            var r = mfdCard.Inner;
            int pw = Math.Min(r.Width, S(560));
            int ph = pw * 30 / 100;
            preview.SetBounds(r.X + (r.Width - pw) / 2, r.Y, pw, ph);
            int y = r.Y + ph + S(18);
            int alW = S(100);
            for (int i = 0; i < 3; i++)
            {
                lines[i].SetBounds(r.X, y, r.Width - alW - S(8), S(28));
                aligns[i].SetBounds(r.Right - alW, y, alW, S(28));
                y += S(36);
            }
            presets.SetBounds(r.X, y + S(2), S(180), S(28));
            y += S(42);
            tokenHint.SetBounds(r.X, y, r.Width, S(40));
            y += S(44);
            tokens.SetBounds(r.X, y, r.Width, Math.Max(0, r.Bottom - y));
        }

        void LayoutClock()
        {
            var st = new Stacker(clockCard, S(6));
            st.Add(sync, S(30)).Add(h24, S(30)).Skip(S(6));
            int tw = S(100);
            foreach (var row in new[] { new Control[] { zone2Label, zone2, h24_2 }, new Control[] { zone3Label, zone3, h24_3 } })
            {
                int y = st.Y;
                st.Add(row[0], S(18));
                var r = clockCard.Inner;
                row[1].SetBounds(r.X, st.Y, r.Width - tw - S(8), S(28));
                row[2].SetBounds(r.Right - tw, st.Y, tw, S(28));
                st.Skip(S(36));
            }
            st.Add(dateLabel, S(18)).Add(dateFmt, S(28)).Skip(S(6));
            st.Add(syncNow, S(32));
        }

        public override void Reload()
        {
            loading = true;
            var ds = Core.Current.Display;
            for (int i = 0; i < 3; i++)
            {
                lines[i].Text = ds.Lines[i];
                aligns[i].SelectedIndex = Math.Max(0, Math.Min(2, ds.Align[i]));
            }
            presets.SelectedIndex = 0;
            mfdLight.Value = ds.MfdBrightness;
            ledLight.Value = ds.LedBrightness;
            preview.Brightness = ds.MfdBrightness;
            shiftInd.Checked = ds.ShiftOnPinkie;
            sync.Checked = ds.SyncClock;
            h24.Checked = ds.Clock24;
            h24_2.Checked = ds.Clock2_24;
            h24_3.Checked = ds.Clock3_24;
            SelectZone(zone2, ds.Clock2Zone);
            SelectZone(zone3, ds.Clock3Zone);
            dateFmt.SelectedIndex = Math.Max(0, Array.IndexOf(new[] { "DDMMYY", "MMDDYY", "YYMMDD" }, ds.DateFormat));
            loading = false;
        }

        static void SelectZone(DarkCombo c, string id)
        {
            for (int i = 0; i < c.Items.Count; i++)
                if (((ZoneItem)c.Items[i]).Id == id) { c.SelectedIndex = i; return; }
        }

        public override void Tick(InputState input)
        {
            var l = Core.PreviewLines();
            bool changed = false;
            for (int i = 0; i < 3; i++) if (l[i] != preview.Lines[i]) changed = true;
            var sh = Core.Shift;
            bool shift = Core.Current.Display.ShiftOnPinkie && sh != null && sh.Pinkie;
            if (changed || shift != preview.Shift) { preview.Shift = shift; preview.SetLines(l); }
        }
    }
}
