using System;
using System.Drawing;
using System.Windows.Forms;

namespace X52Control
{
    public abstract class Page : DBPanel
    {
        protected readonly AppCore Core;
        public abstract string Title { get; }
        public abstract string Subtitle { get; }
        public abstract string Glyph { get; }

        protected Page(AppCore core)
        {
            Core = core;
            BackColor = Theme.Bg;
        }

        // Called ~30 times a second while the page is visible.
        public virtual void Tick(InputState input) { }

        // Called when the active profile was replaced (switch, revert, rename).
        public virtual void Reload() { }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 0 && Height > 0) DoLayout();
        }

        protected abstract void DoLayout();

        protected static int S(int px) { return Theme.S(px); }
        protected int Gap { get { return S(16); } }
    }

    // Small helper to stack controls vertically inside a card.
    public class Stacker
    {
        int x, y, w;
        readonly int gap;
        public Stacker(Card c, int gap = -1)
        {
            var r = c.Inner;
            x = r.X; y = r.Y; w = r.Width;
            this.gap = gap < 0 ? Theme.S(8) : gap;
        }
        public int Y { get { return y; } }
        public int Width { get { return w; } }
        public Stacker Add(Control c, int height)
        {
            c.SetBounds(x, y, w, height);
            y += height + gap;
            return this;
        }
        public Stacker Row(int height, params Control[] cs)
        {
            int n = cs.Length, cw = (w - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++) cs[i].SetBounds(x + i * (cw + gap), y, cw, height);
            y += height + gap;
            return this;
        }
        public Stacker Skip(int px) { y += px; return this; }
    }

    // Text block that wraps, for hints inside cards.
    public class Hint : Label
    {
        public Hint(string text)
        {
            Text = text;
            Font = Theme.Small;
            ForeColor = Theme.Muted;
            BackColor = Theme.Card;
            AutoSize = false;
            UseMnemonic = false;
        }
    }

    public class InputDialog : Form
    {
        readonly TextBox box;
        public string Value { get { return box.Text; } }

        public InputDialog(string title, string prompt, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Card;
            ClientSize = new Size(Theme.S(380), Theme.S(150));
            var lbl = Fields.Label(prompt, Theme.Body, Theme.Text);
            lbl.BackColor = Theme.Card;
            lbl.SetBounds(Theme.S(16), Theme.S(14), Theme.S(348), Theme.S(22));
            box = Fields.TextBox(initial);
            box.SetBounds(Theme.S(16), Theme.S(44), Theme.S(348), Theme.S(28));
            var ok = new FlatButton("OK", ButtonKind.Primary);
            ok.SetBounds(Theme.S(176), Theme.S(98), Theme.S(90), Theme.S(32));
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            var cancel = new FlatButton("Cancel");
            cancel.SetBounds(Theme.S(274), Theme.S(98), Theme.S(90), Theme.S(32));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.AddRange(new Control[] { lbl, box, ok, cancel });
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; e.SuppressKeyPress = true; }
            };
            HandleCreated += delegate { Theme.DarkTitleBar(Handle); };
            Shown += delegate { box.SelectAll(); box.Focus(); };
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string initial)
        {
            using (var d = new InputDialog(title, prompt, initial))
                return d.ShowDialog(owner) == DialogResult.OK ? d.Value : null;
        }
    }
}
