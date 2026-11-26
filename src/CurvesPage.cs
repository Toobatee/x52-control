using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    // Axis picker with a thumbnail of each axis' curve in the mode being edited.
    public class AxisList : Visual
    {
        public Func<AxisDef, CurveSettings> CurveFor;
        public Func<AxisDef, string> TagFor;
        public Func<AxisDef, double> ValueFor;
        int selected, hover = -1;
        public event EventHandler SelectedChanged;
        public int SelectedIndex { get { return selected; } set { selected = value; Invalidate(); } }
        public AxisDef Selected { get { return X52Layout.Axes[selected]; } }
        int RowH { get { return Theme.S(58); } }

        public AxisList() { Cursor = Cursors.Hand; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = e.Y / RowH;
            if (h >= X52Layout.Axes.Length) h = -1;
            if (h != hover) { hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = e.Y / RowH;
            if (i >= 0 && i < X52Layout.Axes.Length && i != selected)
            {
                selected = i;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            for (int i = 0; i < X52Layout.Axes.Length; i++)
            {
                var ax = X52Layout.Axes[i];
                var r = new RectangleF(0, i * RowH + 2, Width - 1, RowH - 4);
                if (i == selected || i == hover)
                    using (var path = Theme.Round(r, Theme.Sf(8)))
                    using (var b = new SolidBrush(i == selected ? Theme.AccentDim : Theme.CardHover)) g.FillPath(b, path);
                // thumbnail
                var t = new RectangleF(r.X + Theme.S(8), r.Y + Theme.S(7), RowH - Theme.S(18), RowH - Theme.S(18));
                using (var b = new SolidBrush(Theme.Field)) g.FillRectangle(b, t);
                var c = CurveFor != null ? CurveFor(ax) : null;
                if (c != null)
                {
                    var pts = c.BuildPoints().Select(p => new PointF(t.X + (float)p.X * t.Width, t.Bottom - (float)p.Y * t.Height)).ToArray();
                    if (pts.Length > 1) using (var pen = new Pen(i == selected ? Theme.Accent : Theme.Muted, Theme.Sf(1.6f))) g.DrawLines(pen, pts);
                }
                float tx = t.Right + Theme.S(10);
                Theme.Draw(g, ax.Name, Theme.Bold, Theme.Text, new RectangleF(tx, r.Y + Theme.S(6), r.Right - tx - 4, Theme.S(20)));
                string tag = TagFor != null ? TagFor(ax) : "";
                Theme.Draw(g, tag, Theme.Small, tag.StartsWith("Curved") ? Theme.Amber : Theme.Muted, new RectangleF(tx, r.Y + Theme.S(24), r.Right - tx - 4, Theme.S(16)));
                double v = ValueFor != null ? ValueFor(ax) : -1;
                var bar = new RectangleF(tx, r.Bottom - Theme.S(10), r.Right - tx - Theme.S(10), Theme.S(3));
                using (var b = new SolidBrush(Theme.Field)) g.FillRectangle(b, bar);
                if (v >= 0)
                {
                    float x0 = ax.DefaultCentered ? bar.X + bar.Width / 2 : bar.X, x1 = bar.X + (float)v * bar.Width;
                    using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, Math.Min(x0, x1), bar.Y, Math.Max(1, Math.Abs(x1 - x0)), bar.Height);
                }
            }
        }
    }

    public class CurvesPage : Page
    {
        public override string Title { get { return "Curves"; } }
        public override string Subtitle { get { return "Curves and deadzones run inside the X52 driver, so every game sees them"; } }
        public override string Glyph { get { return ""; } }

        readonly Card axesCard = new Card("Axes"), editorCard = new Card(""), shapeCard = new Card("Shape");
        readonly AxisList axisList = new AxisList();
        readonly Segmented modes = new Segmented("Mode 1", "Mode 2", "Mode 3");
        readonly Segmented layer = new Segmented("Normal", "Pinkie");
        readonly CurveEditor editor = new CurveEditor();
        readonly Label banner = Fields.Label("", Theme.Small, Theme.Muted);
        readonly FlatButton bannerButton = new FlatButton("Customize");
        readonly Segmented kind = new Segmented("Centered", "Full range");
        readonly Slider deadCenter = new Slider("Center deadzone", 0, 40, 0), deadLow = new Slider("Low-end deadzone", 0, 40, 0),
            deadHigh = new Slider("Outer deadzone", 0, 40, 0), curvature = new Slider("Curvature", -100, 100, 0), maxOut = new Slider("Output limit", 10, 100, 100);
        readonly FlatButton pLinear = new FlatButton("Linear"), pSmooth = new FlatButton("Smooth"), pPrecise = new FlatButton("Precise"),
            pStrong = new FlatButton("Strong"), pSnappy = new FlatButton("Snappy"), pDead = new FlatButton("+5% dz");
        readonly Toggle custom = new Toggle("Custom points", false) { Hint = "drag points · double-click adds · right-click removes" };
        readonly FlatButton allModes = new FlatButton("All modes"), reset = new FlatButton("Reset");
        readonly Hint shapeHint = new Hint("");
        bool loading;

        public CurvesPage(AppCore core) : base(core)
        {
            axesCard.Controls.Add(axisList);
            editorCard.Controls.AddRange(new Control[] { banner, bannerButton, editor });
            shapeCard.Controls.AddRange(new Control[] { kind, deadCenter, deadLow, deadHigh, curvature, maxOut, pLinear, pSmooth, pPrecise, pStrong, pSnappy, pDead, custom, allModes, reset, shapeHint });
            Controls.AddRange(new Control[] { axesCard, modes, layer, editorCard, shapeCard });
            banner.BackColor = Theme.Card;

            axisList.CurveFor = ax => Core.Current.Effective(ShiftId, ax.Usage);
            axisList.TagFor = TagFor;
            axisList.ValueFor = ax => Core.Input != null ? Core.Input.Norm(1, ax.Usage) : -1;
            axisList.SelectedChanged += delegate { Bind(); };
            modes.SelectedIndexChanged += delegate { Bind(); };
            layer.SelectedIndexChanged += delegate { Bind(); };

            curvature.Format = v => v == 0 ? "none" : (v > 0 ? "+" : "") + v + "%";
            foreach (var s in new[] { deadCenter, deadLow, deadHigh, maxOut }) s.Format = v => v + "%";
            foreach (var s in new[] { deadCenter, deadLow, deadHigh, curvature, maxOut }) s.ValueChanged += delegate { FromControls(); };
            kind.SelectedIndexChanged += delegate { Edit(c => c.Centered = kind.SelectedIndex == 0); };
            custom.CheckedChanged += delegate { Edit(c => { if (custom.Checked) SeedCustom(c); c.UseCustom = custom.Checked; }); };
            editor.CurveChanged += delegate { Core.Edited(true); axisList.Invalidate(); };

            pLinear.Click += delegate { Preset(0, 0, 0, 1); };
            pSmooth.Click += delegate { Preset(0.35, 0.02, 0, 1); };
            pPrecise.Click += delegate { Preset(0.65, 0.03, 0, 1); };
            pStrong.Click += delegate { Preset(1.0, 0.04, 0, 1); };
            pSnappy.Click += delegate { Preset(-0.4, 0, 0, 1); };
            pDead.Click += delegate { Edit(c => { if (c.Centered) c.DeadCenter = Math.Min(0.4, c.DeadCenter + 0.05); else c.DeadLow = Math.Min(0.4, c.DeadLow + 0.05); c.UseCustom = false; }); };
            allModes.Click += delegate { UseInAllModes(); };
            reset.Click += delegate { ResetCurve(); };
            bannerButton.Click += delegate { BannerAction(); };

            axesCard.Resize += delegate { var r = axesCard.Inner; axisList.SetBounds(r.X - S(6), r.Y, r.Width + S(12), r.Height); };
            editorCard.Resize += delegate { LayoutEditor(); };
            shapeCard.Resize += delegate { LayoutShape(); };
            Bind();
        }

        string ShiftId { get { return "M" + (modes.SelectedIndex + 1) + (layer.SelectedIndex == 1 ? "P" : ""); } }
        ShiftDef ViewShift { get { return X52Layout.Shift(ShiftId); } }
        AxisDef Axis { get { return axisList.Selected; } }

        string TagFor(AxisDef ax)
        {
            string from;
            var c = Core.Current.Effective(ShiftId, ax.Usage, out from);
            string shape = c.IsLinear ? "Linear" : "Curved";
            if (from == null || from == ShiftId) return shape;
            return shape + " · from " + X52Layout.Shift(from).Name;
        }

        protected override void DoLayout()
        {
            int leftW = S(240), rightW = S(290);
            axesCard.SetBounds(0, 0, leftW, Height);
            int cx = leftW + Gap, cw = Width - leftW - rightW - Gap * 2;
            int mw = (cw - S(10)) * 3 / 5;
            modes.SetBounds(cx, 0, mw, S(38));
            layer.SetBounds(cx + mw + S(10), 0, cw - mw - S(10), S(38));
            editorCard.SetBounds(cx, S(38) + Gap, cw, Height - S(38) - Gap);
            shapeCard.SetBounds(cx + cw + Gap, 0, rightW, Height);
        }

        void LayoutEditor()
        {
            var r = editorCard.Inner;
            int bh = S(38);
            bannerButton.Width = bannerButton.PreferredWidth;
            bannerButton.SetBounds(r.Right - bannerButton.Width, r.Y, bannerButton.Width, S(32));
            banner.SetBounds(r.X, r.Y - S(2), r.Width - bannerButton.Width - S(10), bh);
            editor.SetBounds(r.X, r.Y + bh + S(6), r.Width, r.Height - bh - S(6));
        }

        void LayoutShape()
        {
            var st = new Stacker(shapeCard);
            st.Add(kind, S(34)).Skip(S(4));
            if (deadCenter.Visible) st.Add(deadCenter, S(46));
            if (deadLow.Visible) st.Add(deadLow, S(46));
            st.Add(deadHigh, S(46)).Add(curvature, S(46)).Add(maxOut, S(46)).Skip(S(4));
            st.Row(S(30), pLinear, pSmooth, pPrecise).Row(S(30), pStrong, pSnappy, pDead).Skip(S(4));
            st.Add(custom, S(40)).Skip(S(2));
            st.Row(S(32), allModes, reset);
            shapeHint.SetBounds(st.Y > 0 ? shapeCard.Inner.X : 0, st.Y, st.Width, Math.Max(0, shapeCard.Inner.Bottom - st.Y));
            foreach (var b in new[] { pLinear, pSmooth, pPrecise, pStrong, pSnappy, pDead, allModes, reset }) b.Font = Theme.Body;
        }

        // The curve being edited, or null if this mode inherits it.
        CurveSettings Editable(bool create)
        {
            var c = Core.Current.Explicit(ShiftId, Axis.Usage);
            if (c == null && create && ViewShift.Fallback == null)
            {
                c = CurveSettings.Linear(Axis.DefaultCentered);
                Core.Current.Curves[Profile.Key(ShiftId, Axis.Usage)] = c;
            }
            return c;
        }

        public override void Reload() { Bind(); }

        public void Show(int axisIndex, int mode, bool pinkieLayer)
        {
            axisList.SelectedIndex = axisIndex;
            modes.SelectedIndex = mode - 1;
            layer.SelectedIndex = pinkieLayer ? 1 : 0;
            Bind();
        }

        void Bind()
        {
            loading = true;
            string from;
            var eff = Core.Current.Effective(ShiftId, Axis.Usage, out from);
            var own = Editable(false);
            bool root = ViewShift.Fallback == null;
            bool inherited = own == null && !root;
            editor.Curve = eff;
            editor.Faded = inherited;
            editorCard.Title = Axis.Name + "  ·  " + ViewShift.Name;
            if (inherited)
            {
                banner.Text = "Inherits " + X52Layout.Shift(ViewShift.Fallback).Name + (from == null ? " (linear)" : "");
                bannerButton.Text = "Customize";
            }
            else if (!root)
            {
                banner.Text = "Own curve for " + ViewShift.Name;
                bannerButton.Text = "Revert to " + X52Layout.Shift(ViewShift.Fallback).Name;
            }
            else
            {
                banner.Text = "Modes 2, 3 and the pinkie layers use this unless you customize them";
                bannerButton.Text = "Edit Mode 2";
            }
            bannerButton.Kind = inherited ? ButtonKind.Primary : ButtonKind.Secondary;

            var c = eff;
            kind.SelectedIndex = c.Centered ? 0 : 1;
            deadCenter.Value = (int)Math.Round(c.DeadCenter * 100);
            deadLow.Value = (int)Math.Round(c.DeadLow * 100);
            deadHigh.Value = (int)Math.Round(c.DeadHigh * 100);
            curvature.Value = (int)Math.Round(c.Curvature * 100);
            maxOut.Value = (int)Math.Round(c.MaxOutput * 100);
            custom.Checked = c.UseCustom;
            deadCenter.Visible = c.Centered;
            deadLow.Visible = !c.Centered;
            bool editable = !inherited;
            foreach (Control ctl in shapeCard.Controls) ctl.Enabled = editable;
            foreach (var s in new[] { deadCenter, deadLow, deadHigh, curvature, maxOut }) s.Enabled = editable && !c.UseCustom;
            shapeHint.Text = inherited ? "This layer inherits its curve. Press \"Customize\" to give it its own."
                : c.UseCustom ? "Custom points mode: edit the curve directly in the graph. Curves must rise left to right; the driver can't invert axes."
                : "Curvature > 0 softens the centre for fine control; < 0 makes small movements more aggressive.";
            var marks = new bool[3];
            for (int m = 0; m < 3; m++) marks[m] = Core.Current.Explicit("M" + (m + 1) + (layer.SelectedIndex == 1 ? "P" : ""), Axis.Usage) != null;
            modes.Marked = marks;
            modes.Invalidate();
            loading = false;
            LayoutShape();
            LayoutEditor();
            editorCard.Invalidate();
            axisList.Invalidate();
        }

        void Edit(Action<CurveSettings> change)
        {
            if (loading) return;
            var c = Editable(true);
            if (c == null) return;
            change(c);
            Core.Edited(true);
            Bind();
        }

        void FromControls()
        {
            if (loading) return;
            var c = Editable(true);
            if (c == null) return;
            c.DeadCenter = deadCenter.Value / 100.0;
            c.DeadLow = deadLow.Value / 100.0;
            c.DeadHigh = deadHigh.Value / 100.0;
            c.Curvature = curvature.Value / 100.0;
            c.MaxOutput = maxOut.Value / 100.0;
            editor.Curve = c;
            Core.Edited(true);
            axisList.Invalidate();
        }

        void Preset(double k, double dz, double outer, double max)
        {
            Edit(c =>
            {
                c.UseCustom = false;
                c.Curvature = k;
                if (c.Centered) { c.DeadCenter = dz; c.DeadLow = 0; } else { c.DeadLow = dz; c.DeadCenter = 0; }
                c.DeadHigh = outer;
                c.MaxOutput = max;
            });
        }

        static void SeedCustom(CurveSettings c)
        {
            if (c.Custom != null && c.Custom.Count >= 2 && c.UseCustom) return;
            var xs = c.Centered ? new[] { 0, 0.15, 0.3, 0.5, 0.7, 0.85, 1 } : new[] { 0, 0.25, 0.5, 0.75, 1 };
            c.Custom = xs.Select(x => new CurvePoint(x, Math.Round(c.EvalParametric(x), 4))).ToList();
        }

        void BannerAction()
        {
            var own = Editable(false);
            if (ViewShift.Fallback == null)
            {
                modes.SelectedIndex = 1;
                Bind();
                return;
            }
            string key = Profile.Key(ShiftId, Axis.Usage);
            if (own == null) Core.Current.Curves[key] = Core.Current.Effective(ShiftId, Axis.Usage).Clone();
            else Core.Current.Curves.Remove(key);
            Core.Edited(true);
            Bind();
        }

        void UseInAllModes()
        {
            var c = Core.Current.Effective(ShiftId, Axis.Usage).Clone();
            foreach (var sh in X52Layout.Shifts) Core.Current.Curves.Remove(Profile.Key(sh.Id, Axis.Usage));
            if (!c.IsLinear || c.Centered != Axis.DefaultCentered) Core.Current.Curves[Profile.Key("M1", Axis.Usage)] = c;
            Core.Edited(true);
            Bind();
        }

        void ResetCurve()
        {
            string key = Profile.Key(ShiftId, Axis.Usage);
            if (ViewShift.Fallback == null) Core.Current.Curves.Remove(key);
            else Core.Current.Curves[key] = CurveSettings.Linear(Axis.DefaultCentered);
            Core.Edited(true);
            Bind();
        }

        int lastValueHash;
        public override void Tick(InputState s)
        {
            double output = s != null ? s.Norm(1, Axis.Usage) : -1;
            if (output >= 0)
            {
                // Recover the physical position from the curve the driver is applying right now,
                // then show where that position lands on the curve being viewed.
                var live = Core.Shift ?? X52Layout.Shift("M1");
                var applied = Core.AppliedOk ? Core.Current.Effective(live.Id, Axis.Usage).BuildPoints() : CurveSettings.Linear(true).BuildPoints();
                double phys = CurveSettings.Invert(applied, output);
                editor.LiveInput = phys;
                editor.LiveOutput = CurveSettings.Eval(editor.Curve.BuildPoints(), phys);
            }
            else editor.LiveInput = editor.LiveOutput = -1;
            int hash = s == null ? 0 : (int)(s.Sequence % 4);
            editor.Invalidate();
            if (hash != lastValueHash) { lastValueHash = hash; axisList.Invalidate(); }
        }
    }
}
