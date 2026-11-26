using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace X52Control
{
    public class SettingsPage : Page
    {
        public override string Title { get { return "Settings"; } }
        public override string Subtitle { get { return "Startup, Logitech software and device details"; } }
        public override string Glyph { get { return ""; } }

        readonly Card appCard = new Card("App"), logiCard = new Card("Logitech software"), devCard = new Card("Device"), aboutCard = new Card("How this works");
        readonly Toggle startup = new Toggle("Start with Windows", false) { Hint = "starts minimised to the tray and loads your profile" };
        readonly Toggle tray = new Toggle("Close button keeps running in the tray", true) { Hint = "needed for the live MFD and to re-apply after replugging" };
        readonly Toggle live = new Toggle("Apply curve edits instantly", true) { Hint = "otherwise use \"Apply now\" on the Profiles page" };
        readonly Label logiStatus = Fields.Label("", Theme.Body, Theme.Text);
        readonly Hint logiHint = new Hint("Keep Logitech's X52 driver installed: its kernel drivers are what this app talks to. Their tray apps (ST.exe, X52_Profiler, FlightSupport) aren't needed and can overwrite your profile when the stick is plugged in. To stop them starting, turn off \"X52\" and \"FlightSupport\" in Task Manager → Startup apps.");
        readonly FlatButton stopLogi = new FlatButton("Close Logitech tray apps"), refresh = new FlatButton("Refresh");
        readonly Label devInfo = Fields.Label("", Theme.Mono, Theme.Text);
        readonly FlatButton openFolder = new FlatButton("Open profile folder");
        readonly Hint about = new Hint(
            "X52 Control replaces Logitech's X52 software but keeps their kernel drivers (SaiK075C / SaiU075C), " +
            "which already contain a curve engine, an MFD driver and a USB command channel. The app generates a driver profile " +
            "from your settings and loads it through the driver's own interface, so curves work in every game with no virtual joystick.\r\n\r\n" +
            "Known limits: the driver can't invert axes (decreasing curves saturate) and the non-Pro X52 has no per-button LED colour control, only brightness.");
        static readonly string[] LogiApps = { "ST", "X52_Profiler", "FlightSupport" };

        public SettingsPage(AppCore core) : base(core)
        {
            appCard.Controls.AddRange(new Control[] { startup, tray, live });
            logiStatus.BackColor = Theme.Card;
            logiCard.Controls.AddRange(new Control[] { logiStatus, logiHint, stopLogi, refresh });
            devInfo.BackColor = Theme.Card;
            devCard.Controls.AddRange(new Control[] { devInfo, openFolder });
            about.Font = Theme.Small;
            aboutCard.Controls.Add(about);
            Controls.AddRange(new Control[] { appCard, logiCard, devCard, aboutCard });

            startup.Checked = Core.Settings.StartWithWindows;
            tray.Checked = Core.Settings.CloseToTray;
            live.Checked = Core.Settings.LiveApply;
            startup.CheckedChanged += delegate
            {
                try { Core.SetStartWithWindows(startup.Checked); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "X52 Control"); startup.Checked = Core.Settings.StartWithWindows; }
            };
            tray.CheckedChanged += delegate { Core.Settings.CloseToTray = tray.Checked; Core.Settings.Save(); };
            live.CheckedChanged += delegate { Core.Settings.LiveApply = live.Checked; Core.Settings.Save(); };
            stopLogi.Click += delegate { StopLogitech(); };
            refresh.Click += delegate { RefreshLogi(); };
            openFolder.Click += delegate { Process.Start("explorer.exe", Profile.ProfileDir); };

            appCard.Resize += delegate { new Stacker(appCard).Add(startup, S(40)).Add(tray, S(40)).Add(live, S(40)); };
            logiCard.Resize += delegate
            {
                var st = new Stacker(logiCard);
                st.Add(logiStatus, S(24)).Add(logiHint, S(104));
                stopLogi.Width = stopLogi.PreferredWidth;
                var r = logiCard.Inner;
                stopLogi.SetBounds(r.X, st.Y, stopLogi.Width, S(32));
                refresh.SetBounds(stopLogi.Right + S(8), st.Y, refresh.PreferredWidth, S(32));
            };
            devCard.Resize += delegate
            {
                var r = devCard.Inner;
                devInfo.SetBounds(r.X, r.Y, r.Width, r.Height - S(42));
                openFolder.SetBounds(r.X, r.Bottom - S(32), openFolder.PreferredWidth, S(32));
            };
            aboutCard.Resize += delegate { var r = aboutCard.Inner; about.SetBounds(r.X, r.Y, r.Width, r.Height); };
            RefreshLogi();
        }

        void RefreshLogi()
        {
            var running = LogiApps.Where(n => Process.GetProcessesByName(n).Length > 0).ToArray();
            logiStatus.Text = running.Length == 0 ? "No Logitech X52 tray apps are running."
                : "Running: " + string.Join(", ", running.Select(n => n + ".exe"));
            logiStatus.ForeColor = running.Length == 0 ? Theme.Good : Theme.Amber;
            stopLogi.Enabled = running.Length > 0;
        }

        void StopLogitech()
        {
            if (MessageBox.Show(FindForm(), "Close ST.exe, X52_Profiler.exe and FlightSupport.exe now? They'll start again at next sign-in unless you remove them from startup (Task Manager → Startup apps).",
                "X52 Control", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            foreach (var n in LogiApps)
                foreach (var p in Process.GetProcessesByName(n))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch (Exception) { }
                }
            RefreshLogi();
            Core.ApplyNow();
        }

        protected override void DoLayout()
        {
            int colW = (Width - Gap) / 2;
            appCard.SetBounds(0, 0, colW, S(186));
            logiCard.SetBounds(0, S(186) + Gap, colW, Height - S(186) - Gap);
            int devH = Math.Max(S(300), Height - S(290) - Gap);
            devCard.SetBounds(colW + Gap, 0, Width - colW - Gap, devH);
            aboutCard.SetBounds(colW + Gap, devH + Gap, Width - colW - Gap, Height - devH - Gap);
        }

        int lastVersion = -1;
        public override void Tick(InputState input)
        {
            if (Core.StateVersion == lastVersion) return;
            lastVersion = Core.StateVersion;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(Core.Connected ? "Connected" : "Not connected");
            sb.AppendLine();
            sb.AppendLine("Model           " + Core.Model);
            sb.AppendLine("Driver          " + Core.DriverVersion);
            sb.AppendLine("Mode            " + (Core.Shift != null ? Core.Shift.Name : "-"));
            sb.AppendLine("Profile loaded  " + (Core.AppliedOk ? "yes" : "no"));
            sb.AppendLine();
            sb.AppendLine("Driver profile file:");
            sb.AppendLine(Wrap(Core.DriverProfile));
            sb.AppendLine();
            sb.AppendLine("Device interface:");
            sb.AppendLine(Wrap(Core.DevicePath));
            if (!string.IsNullOrEmpty(Core.LastError)) { sb.AppendLine(); sb.AppendLine("Last message: " + Core.LastError); }
            devInfo.Text = sb.ToString();
        }

        static string Wrap(string s)
        {
            if (string.IsNullOrEmpty(s)) return "-";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i += 48) sb.AppendLine(s.Substring(i, Math.Min(48, s.Length - i)));
            return sb.ToString().TrimEnd();
        }
    }
}
