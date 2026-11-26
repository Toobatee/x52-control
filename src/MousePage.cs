using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    public class MousePage : Page
    {
        public override string Title { get { return "Mouse"; } }
        public override string Subtitle { get { return "Throttle ministick pointer, scroll wheel and mouse buttons"; } }
        public override string Glyph { get { return ""; } }

        readonly Card engineCard = new Card("Engine"), pointerCard = new Card("Pointer") { Subtitle = "ministick" }, wheelCard = new Card("Scroll wheel & buttons");
        readonly Segmented engine = new Segmented("Smooth (X52 Control)", "Classic (Logitech driver)");
        readonly Hint engineHint = new Hint("");

        readonly Toggle pointerOn = new Toggle("Ministick moves the mouse pointer", true) { Hint = "turn off to give it to games as two joystick axes" };
        readonly StickView mini = new StickView { Caption = "Live" };
        readonly Label speedReadout = Fields.Label("", Theme.Bold, Theme.Accent);
        readonly Slider speed = new Slider("Top speed", 100, 3000, 700);
        readonly Slider curve = new Slider("Fine control", 100, 400, 200);
        readonly Slider dead = new Slider("Deadzone", 0, 3, 0);
        readonly Toggle invertY = new Toggle("Invert up/down", false);
        readonly Slider classicSpeed = new Slider("Driver speed", 1, 30, 15);
        readonly Hint pointerHint = new Hint("The ministick only has 8 positions in each direction. \"Fine control\" makes the first few slow so you can aim precisely, then ramps up to the top speed.");

        readonly Toggle wheelOn = new Toggle("Throttle wheel scrolls", true);
        readonly Slider amount = new Slider("Scroll per click", 10, 300, 100);
        readonly Toggle smooth = new Toggle("Smooth scrolling", true) { Hint = "glides instead of jumping a whole notch" };
        readonly Toggle reverse = new Toggle("Reverse direction", false);
        readonly Toggle buttons = new Toggle("Mouse buttons", true) { Hint = "mouse fire = left click, wheel click = right click" };
        readonly Label testLabel = Fields.Label("Try it here:", Theme.Small, Theme.Muted);
        readonly TextBox testBox = Fields.TextBox("");
        bool loading;

        public MousePage(AppCore core) : base(core)
        {
            engineCard.Controls.AddRange(new Control[] { engine, engineHint });
            pointerCard.Controls.AddRange(new Control[] { pointerOn, mini, speedReadout, speed, curve, dead, invertY, classicSpeed, pointerHint });
            testLabel.BackColor = speedReadout.BackColor = Theme.Card;
            speedReadout.TextAlign = ContentAlignment.MiddleLeft;
            testBox.Multiline = true;
            testBox.ReadOnly = true;
            testBox.ScrollBars = ScrollBars.Vertical;
            testBox.Text = string.Join("\r\n", Enumerable.Range(1, 300).Select(i => "Line " + i + (i % 10 == 0 ? "   ------------" : "")));
            wheelCard.Controls.AddRange(new Control[] { wheelOn, amount, smooth, reverse, buttons, testLabel, testBox });
            Controls.AddRange(new Control[] { engineCard, pointerCard, wheelCard });

            speed.Format = v => v + " px/s";
            curve.Format = v => v <= 100 ? "linear" : (v / 100.0).ToString("0.0") + "×";
            dead.Format = v => v == 0 ? "none" : v + (v == 1 ? " step" : " steps");
            amount.Format = v => (v / 100.0).ToString("0.##") + (v == 100 ? " notch" : " notches");

            engine.SelectedIndexChanged += delegate { if (loading) return; Core.Current.MouseClassic = engine.SelectedIndex == 1; Changed(true); };
            pointerOn.CheckedChanged += delegate { Core.Current.MouseMinistick = pointerOn.Checked; Changed(true); };
            speed.ValueChanged += delegate { Core.Current.PointerSpeed = speed.Value; Changed(false); };
            curve.ValueChanged += delegate { Core.Current.PointerCurve = curve.Value; Changed(false); };
            dead.ValueChanged += delegate { Core.Current.PointerDeadzone = dead.Value; Changed(false); };
            invertY.CheckedChanged += delegate { Core.Current.PointerInvertY = invertY.Checked; Changed(false); };
            classicSpeed.ValueChanged += delegate { Core.Current.MouseSpeed = classicSpeed.Value; Changed(true); };
            wheelOn.CheckedChanged += delegate { Core.Current.WheelScroll = wheelOn.Checked; Changed(true); };
            amount.ValueChanged += delegate { Core.Current.ScrollAmount = amount.Value; Changed(false); };
            smooth.CheckedChanged += delegate { Core.Current.SmoothScroll = smooth.Checked; Changed(false); };
            reverse.CheckedChanged += delegate { Core.Current.ReverseScroll = reverse.Checked; Changed(Core.Current.MouseClassic); };
            buttons.CheckedChanged += delegate { Core.Current.MouseButtons = buttons.Checked; Changed(true); };

            engineCard.Resize += delegate
            {
                var r = engineCard.Inner;
                int sw = Math.Min(S(460), r.Width / 2);
                engine.SetBounds(r.X, r.Y, sw, S(34));
                engineHint.SetBounds(r.X + sw + S(16), r.Y - S(4), r.Width - sw - S(16), S(44));
            };
            pointerCard.Resize += delegate { LayoutPointer(); };
            wheelCard.Resize += delegate { LayoutWheel(); };
            Reload();
        }

        void Changed(bool driver)
        {
            if (loading) return;
            Core.Edited(driver);
            Bind();
        }

        protected override void DoLayout()
        {
            int engineH = S(96);
            engineCard.SetBounds(0, 0, Width, engineH);
            int colW = (Width - Gap) / 2;
            pointerCard.SetBounds(0, engineH + Gap, colW, Height - engineH - Gap);
            wheelCard.SetBounds(colW + Gap, engineH + Gap, Width - colW - Gap, Height - engineH - Gap);
        }

        void LayoutPointer()
        {
            var st = new Stacker(pointerCard);
            st.Add(pointerOn, S(40));
            var r = pointerCard.Inner;
            int ms = S(110);
            mini.SetBounds(r.X, st.Y, ms, ms + S(22));
            speedReadout.SetBounds(r.X + ms + S(16), st.Y + ms / 2 - S(14), r.Width - ms - S(16), S(28));
            st.Skip(ms + S(30));
            if (Core.Current.MouseClassic) st.Add(classicSpeed, S(46));
            else st.Add(speed, S(46)).Add(curve, S(46)).Add(dead, S(46)).Add(invertY, S(30));
            st.Skip(S(4));
            pointerHint.SetBounds(r.X, st.Y, r.Width, Math.Max(0, r.Bottom - st.Y));
        }

        void LayoutWheel()
        {
            var st = new Stacker(wheelCard);
            st.Add(wheelOn, S(30));
            if (!Core.Current.MouseClassic) st.Add(amount, S(46)).Add(smooth, S(40));
            st.Add(reverse, S(30));
            st.Skip(S(6)).Add(buttons, S(40)).Skip(S(6)).Add(testLabel, S(18));
            var r = wheelCard.Inner;
            testBox.SetBounds(r.X, st.Y, r.Width, Math.Max(S(40), r.Bottom - st.Y));
        }

        public override void Reload()
        {
            loading = true;
            var p = Core.Current;
            engine.SelectedIndex = p.MouseClassic ? 1 : 0;
            pointerOn.Checked = p.MouseMinistick;
            speed.Value = p.PointerSpeed;
            curve.Value = p.PointerCurve;
            dead.Value = p.PointerDeadzone;
            invertY.Checked = p.PointerInvertY;
            classicSpeed.Value = p.MouseSpeed;
            wheelOn.Checked = p.WheelScroll;
            amount.Value = p.ScrollAmount;
            smooth.Checked = p.SmoothScroll;
            reverse.Checked = p.ReverseScroll;
            buttons.Checked = p.MouseButtons;
            loading = false;
            Bind();
        }

        void Bind()
        {
            var p = Core.Current;
            bool classic = p.MouseClassic;
            engineHint.Text = classic
                ? "Logitech's driver does it. Works without X52 Control running, but coarse: a few fixed speeds, a full notch per wheel click."
                : "Eased pointer speed and smooth, adjustable scrolling. Needs X52 Control running (the tray is enough).";
            speed.Visible = curve.Visible = dead.Visible = invertY.Visible = !classic;
            classicSpeed.Visible = classic;
            amount.Visible = smooth.Visible = !classic;
            foreach (Control c in new Control[] { speed, curve, dead, invertY, classicSpeed }) c.Enabled = p.MouseMinistick;
            foreach (Control c in new Control[] { amount, smooth, reverse }) c.Enabled = p.WheelScroll;
            LayoutPointer();
            LayoutWheel();
        }

        public override void Tick(InputState s)
        {
            double x = s != null ? s.Norm(5, 0x24) : -1, y = s != null ? s.Norm(5, 0x26) : -1;
            mini.SetValue(x, y);
            var p = Core.Current;
            if (s == null || !p.SmoothPointer) { speedReadout.Text = p.MouseMinistick && p.MouseClassic ? "driver handles the pointer" : ""; return; }
            int vx, vy;
            s.Values.TryGetValue(InputState.Key(5, 0x24), out vx);
            s.Values.TryGetValue(InputState.Key(5, 0x26), out vy);
            double c = Math.Max(1, p.PointerCurve / 100.0);
            double fx = MouseEngine.Deflection(vx, p.PointerDeadzone, c), fy = MouseEngine.Deflection(vy, p.PointerDeadzone, c);
            double v = Math.Sqrt(fx * fx + fy * fy) * p.PointerSpeed;
            string t = v < 1 ? "at rest" : string.Format("moving at {0:0} px/s", v);
            if (speedReadout.Text != t) speedReadout.Text = t;
        }
    }
}
