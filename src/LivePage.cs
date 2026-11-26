using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace X52Control
{
    public class LivePage : Page
    {
        public override string Title { get { return "Live input"; } }
        public override string Subtitle { get { return "Everything here is what games see, after your curves are applied"; } }
        public override string Glyph { get { return ""; } }

        readonly Card stickCard = new Card("Flight stick"), throttleCard = new Card("Throttle"), buttonsCard = new Card("Buttons");
        readonly StickView stick = new StickView { Caption = "X / Y" };
        readonly AxisBar twist = new AxisBar { Caption = "Twist (rudder)", Centered = true };
        readonly HatView pov1 = new HatView { Caption = "POV 1 (stick)" }, pov2 = new HatView { Caption = "POV 2 (stick)" }, pov3 = new HatView { Caption = "POV 3 (throttle)" };
        readonly AxisBar thr = new AxisBar { Caption = "Throttle", Vertical = true }, rot1 = new AxisBar { Caption = "Rotary 1", Vertical = true },
            rot2 = new AxisBar { Caption = "Rotary 2", Vertical = true }, slider = new AxisBar { Caption = "Slider", Vertical = true };
        readonly StickView mini = new StickView { Caption = "Ministick" };
        readonly ButtonGrid buttons = new ButtonGrid();
        readonly Hint buttonsHint = new Hint("Mode dial and pinkie are used by the driver to switch curve layers, so games don't see the mode buttons.");

        public LivePage(AppCore core) : base(core)
        {
            stickCard.Controls.AddRange(new Control[] { stick, twist, pov1, pov2 });
            throttleCard.Controls.AddRange(new Control[] { thr, rot1, rot2, slider, mini, pov3 });
            buttonsCard.Controls.AddRange(new Control[] { buttons, buttonsHint });
            Controls.AddRange(new Control[] { stickCard, throttleCard, buttonsCard });
            buttons.Ids.AddRange(new[] { 1, 15, 2, 3, 4, 5, 7, 8, 6, 9, 10, 11, 12, 13, 14, 30, 31, 32, 33, 34, 27, 28, 29, 24, 25, 26 });
            buttons.Consumed = new HashSet<int> { 24, 25, 26 };
            stickCard.Resize += delegate { LayoutStick(); };
            throttleCard.Resize += delegate { LayoutThrottle(); };
            buttonsCard.Resize += delegate
            {
                var r = buttonsCard.Inner;
                buttons.SetBounds(r.X, r.Y, r.Width, Math.Max(10, r.Height - S(26)));
                buttonsHint.SetBounds(r.X, r.Bottom - S(20), r.Width, S(20));
            };
        }

        protected override void DoLayout()
        {
            int topH = Math.Min(S(380), (Height - Gap) * 62 / 100);
            int leftW = (Width - Gap) * 46 / 100;
            stickCard.SetBounds(0, 0, leftW, topH);
            throttleCard.SetBounds(leftW + Gap, 0, Width - leftW - Gap, topH);
            buttonsCard.SetBounds(0, topH + Gap, Width, Height - topH - Gap);
        }

        void LayoutStick()
        {
            var r = stickCard.Inner;
            int hatW = S(110);
            int sz = Math.Min(r.Width - hatW - S(20), r.Height - S(58));
            stick.SetBounds(r.X, r.Y, sz, sz + S(22));
            twist.SetBounds(r.X, r.Y + sz + S(28), sz, S(38));
            int hx = r.X + sz + S(24);
            pov1.SetBounds(hx, r.Y, hatW, S(110));
            pov2.SetBounds(hx, r.Y + S(126), hatW, S(110));
        }

        void LayoutThrottle()
        {
            var r = throttleCard.Inner;
            int barW = S(64);
            int barsH = r.Height;
            thr.SetBounds(r.X, r.Y, barW, barsH);
            rot1.SetBounds(r.X + barW, r.Y, barW, barsH);
            rot2.SetBounds(r.X + barW * 2, r.Y, barW, barsH);
            slider.SetBounds(r.X + barW * 3, r.Y, barW, barsH);
            int rx = r.X + barW * 4 + S(16), rw = r.Right - rx;
            int ms = Math.Min(rw, S(130));
            mini.SetBounds(rx, r.Y, ms, ms + S(22));
            pov3.SetBounds(rx, r.Y + ms + S(34), Math.Min(rw, S(110)), S(110));
        }

        static int HatFromButtons(InputState s, int first)
        {
            bool u = s.Buttons.Contains(first), rt = s.Buttons.Contains(first + 1), d = s.Buttons.Contains(first + 2), l = s.Buttons.Contains(first + 3);
            if (u && rt) return 1; if (rt && d) return 3; if (d && l) return 5; if (l && u) return 7;
            if (u) return 0; if (rt) return 2; if (d) return 4; if (l) return 6;
            return -1;
        }

        public override void Tick(InputState s)
        {
            if (s == null)
            {
                stick.SetValue(-1, -1); mini.SetValue(-1, -1);
                foreach (var b in new[] { twist, thr, rot1, rot2, slider }) b.SetValue(-1);
                return;
            }
            stick.SetValue(s.Norm(1, 0x30), s.Norm(1, 0x31));
            twist.SetValue(s.Norm(1, 0x35));
            thr.SetValue(s.Norm(1, 0x32));
            rot1.SetValue(s.Norm(1, 0x33));
            rot2.SetValue(s.Norm(1, 0x34));
            slider.SetValue(s.Norm(1, 0x36));
            mini.SetValue(s.Norm(5, 0x24), s.Norm(5, 0x26));
            pov1.SetValue(s.Hat);
            pov2.SetValue(HatFromButtons(s, 16));
            pov3.SetValue(HatFromButtons(s, 20));
            var pressed = new HashSet<int>(s.Buttons);
            var sh = Core.Shift;
            if (sh != null) pressed.Add(0x17 + sh.Mode);
            buttons.SetPressed(pressed);
        }
    }
}
