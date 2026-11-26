using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    public class ProfileList : Visual
    {
        public Func<string[]> Names;
        public Func<string> Active;
        public event EventHandler<string> Picked;
        int hover = -1;
        int RowH { get { return Theme.S(40); } }

        public ProfileList() { Cursor = Cursors.Hand; }

        protected override void OnMouseMove(MouseEventArgs e) { int h = e.Y / RowH; if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            var n = Names();
            int i = e.Y / RowH;
            if (i >= 0 && i < n.Length && Picked != null) Picked(this, n[i]);
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Back);
            Theme.Smooth(g);
            var n = Names();
            string act = Active();
            for (int i = 0; i < n.Length; i++)
            {
                var r = new RectangleF(0, i * RowH + 2, Width - 1, RowH - 4);
                bool on = n[i] == act;
                if (on || i == hover)
                    using (var path = Theme.Round(r, Theme.Sf(8)))
                    using (var b = new SolidBrush(on ? Theme.AccentDim : Theme.CardHover)) g.FillPath(b, path);
                using (var b = new SolidBrush(on ? Theme.Accent : Theme.Faint))
                    g.FillEllipse(b, r.X + Theme.S(12), r.Y + r.Height / 2 - Theme.S(4), Theme.S(8), Theme.S(8));
                Theme.Draw(g, n[i], on ? Theme.Bold : Theme.Body, on ? Theme.Text : Theme.Muted, new RectangleF(r.X + Theme.S(30), r.Y, r.Width - Theme.S(36), r.Height));
            }
        }
    }

    public class ProfilesPage : Page
    {
        public override string Title { get { return "Profiles"; } }
        public override string Subtitle { get { return "Each profile holds curves, MFD layout and mouse settings"; } }
        public override string Glyph { get { return ""; } }

        readonly Card listCard = new Card("Profiles"), driverCard = new Card("Driver profile") { Subtitle = "what gets loaded into the X52 driver" };
        readonly ProfileList list = new ProfileList();
        readonly FlatButton add = new FlatButton("New"), dup = new FlatButton("Duplicate"), rename = new FlatButton("Rename"), del = new FlatButton("Delete", ButtonKind.Danger),
            import = new FlatButton("Import…"), export = new FlatButton("Export…");
        readonly TextBox pr0 = Fields.TextBox("");
        readonly FlatButton apply = new FlatButton("Apply now", ButtonKind.Primary), restore = new FlatButton("Restore Logitech default"), copy = new FlatButton("Copy text");

        public ProfilesPage(AppCore core) : base(core)
        {
            list.Names = () => Core.Profiles.Select(p => p.Name).ToArray();
            list.Active = () => Core.Current.Name;
            list.Picked += (s, name) => SwitchTo(name);
            listCard.Controls.AddRange(new Control[] { list, add, dup, rename, del, import, export });
           pr0.Multiline = true;
            pr0.ReadOnly = true;
            pr0.ScrollBars = ScrollBars.Vertical;
            pr0.WordWrap = false;
            pr0.Font = Theme.Mono;
            pr0.BackColor = Theme.Field;
            driverCard.Controls.AddRange(new Control[] { pr0, apply, restore, copy });
            Controls.AddRange(new Control[] { listCard, driverCard });

            add.Click += delegate { if (!ConfirmDiscard()) return; Core.CreateProfile(new Profile { Name = "New profile" }); AfterSwitch(); };
            dup.Click += delegate
            {
                var p = Core.Current.Clone();
                p.Name = Core.Current.Name + " copy";
                Core.CreateProfile(p);
                AfterSwitch();
            };
            rename.Click += delegate
            {
                var n = InputDialog.Ask(FindForm(), "Rename profile", "New name", Core.Current.Name);
                if (n != null) { Core.RenameCurrent(n); AfterSwitch(); }
            };
            del.Click += delegate
            {
                if (Core.Profiles.Count <= 1) { MessageBox.Show(FindForm(), "You need at least one profile.", "X52 Control"); return; }
                if (MessageBox.Show(FindForm(), "Delete profile \"" + Core.Current.Name + "\"?", "X52 Control", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Core.DeleteCurrent();
                AfterSwitch();
            };
            import.Click += delegate { Import(); };
            export.Click += delegate { Export(); };
            apply.Click += delegate { Core.ApplyNow(); };
            restore.Click += delegate
            {
                if (MessageBox.Show(FindForm(), "Load Logitech's stock profile into the driver? Your curves stay saved here and come back the next time you apply or reconnect.",
                    "X52 Control", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK)
                    Core.RestoreLogitechDefault();
            };
            copy.Click += delegate { Clipboard.SetText(pr0.Text); };

            listCard.Resize += delegate
            {
                var r = listCard.Inner;
                int bh = S(32), rows = 3;
                int listH = r.Height - rows * (bh + S(8));
                list.SetBounds(r.X - S(6), r.Y, r.Width + S(12), listH);
                var st = new Stacker(listCard);
                st.Skip(listH);
                st.Row(bh, add, dup).Row(bh, rename, del).Row(bh, import, export);
            };
           driverCard.Resize += delegate
            {
                var r = driverCard.Inner;
                int bh = S(32);
                pr0.SetBounds(r.X, r.Y, r.Width, r.Height - bh - S(10));
                apply.Width = apply.PreferredWidth; restore.Width = restore.PreferredWidth; copy.Width = copy.PreferredWidth;
                apply.SetBounds(r.X, r.Bottom - bh, apply.Width, bh);
                restore.SetBounds(apply.Right + S(8), r.Bottom - bh, restore.Width, bh);
                copy.SetBounds(r.Right - copy.Width, r.Bottom - bh, copy.Width, bh);
            };
            Reload();
        }

        bool ConfirmDiscard()
        {
            if (!Core.Dirty) return true;
            var r = MessageBox.Show(FindForm(), "Save changes to \"" + Core.Current.Name + "\" first?", "X52 Control", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) Core.Save();
            return true;
        }

        void SwitchTo(string name)
        {
            if (name == Core.Current.Name || !ConfirmDiscard()) return;
            Core.Switch(name);
            AfterSwitch();
        }

        void AfterSwitch()
        {
            var f = FindForm() as MainForm;
            if (f != null) f.ProfileReplaced(); else Reload();
        }

        void Import()
        {
            using (var d = new OpenFileDialog { Filter = "X52 Control profile (*.json)|*.json", Title = "Import profile" })
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    var p = Profile.Load(d.FileName);
                    if (string.IsNullOrWhiteSpace(p.Name)) p.Name = Path.GetFileNameWithoutExtension(d.FileName);
                    if (!ConfirmDiscard()) return;
                    Core.CreateProfile(p);
                    AfterSwitch();
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), "Couldn't read that file: " + ex.Message, "X52 Control"); }
            }
        }

        void Export()
        {
            using (var d = new SaveFileDialog { Filter = "X52 Control profile (*.json)|*.json", FileName = Core.Current.Name + ".json", Title = "Export profile" })
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                File.WriteAllText(d.FileName, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(Core.Current));
            }
        }

        void RefreshPr0()
        {
            string t;
            try { t = Core.Current.ToPr0(); } catch (Exception ex) { t = ex.Message; }
            if (t != pr0.Text) pr0.Text = t;
        }

        protected override void DoLayout()
        {
            int leftW = S(280);
            listCard.SetBounds(0, 0, leftW, Height);
            int rx = leftW + Gap, rw = Width - rx;
            driverCard.SetBounds(rx, 0, rw, Height);
        }

        public override void Reload()
        {
            RefreshPr0();
            list.Invalidate();
        }

        // Keeps the preview current when edits happen on other pages.
        int seenVersion = -1;
        public override void Tick(InputState input)
        {
            if (Core.StateVersion == seenVersion) return;
            seenVersion = Core.StateVersion;
            RefreshPr0();
        }
    }
}
