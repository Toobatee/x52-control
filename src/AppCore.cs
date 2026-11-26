using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace X52Control
{
    public class AppSettings
    {
        public string ActiveProfile { get; set; }
        public bool StartWithWindows { get; set; }
        public bool CloseToTray { get; set; }
        public bool LiveApply { get; set; }

        public AppSettings()
        {
            CloseToTray = true;
            LiveApply = true;
        }

        static string FilePath
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "X52Control");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "settings.json");
            }
        }

        public static AppSettings Load()
        {
            try { return new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings(); }
            catch (Exception) { return new AppSettings(); }
        }

        public void Save() { File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this)); }
    }

    // Immutable copy of what the MFD should show, handed to the device thread.
    class DisplaySnapshot
    {
        public string[] Lines;
        public int[] Align;
        public string ProfileName;
        public string DateFormat;
        public bool ShiftOnPinkie;
    }

    // Owns the device: all driver I/O happens on one background thread so USB latency never blocks the UI.
    public sealed class AppCore : IDisposable
    {
        public AppSettings Settings;
        public List<Profile> Profiles = new List<Profile>();
        public Profile Current;
        public bool Dirty;

        // device state (written by the worker thread, read by the UI)
        public volatile bool Connected;
        public volatile string Model = "", DriverVersion = "", DevicePath = "", LastError = "", DriverProfile = "";
        public volatile ShiftDef Shift;
        public volatile bool AppliedOk;
        public int StateVersion;

        volatile HidInput hid;
        MouseEngine mouse;
        public InputState Input { get { if (DemoInput != null) return DemoInput; var h = hid; return h != null ? h.Latest : null; } }
        public InputState DemoInput; // fixed sample state for README screenshots (--shots --demo)

        // Sample connection details for README screenshots, so they can be made with the stick unplugged.
        public void ShowDemoDevice()
        {
            Connected = true;
            Model = "X52 H.O.T.A.S.";
            DriverVersion = "8.0.116.0";
            Shift = X52Layout.Shift("M1");
            AppliedOk = true;
            Bump();
        }

        readonly ConcurrentQueue<Action<X52Driver>> queue = new ConcurrentQueue<Action<X52Driver>>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        Thread worker;
        volatile bool stop;
        volatile DisplaySnapshot display;
        string[] sentLines = new string[3];
        int nextLine;
        long usbRefusedTicks;
        // Last time the X52 refused a USB command; the stick may have re-centred at that moment.
        public DateTime UsbRefusedAt { get { return new DateTime(Interlocked.Read(ref usbRefusedTicks)); } }
        bool? sentShift;
        DateTime lastClockSync = DateTime.MinValue;
        System.Windows.Forms.Timer applyDebounce;

        public static readonly string[] Tokens = { "{time}", "{time12}", "{sec}", "{date}", "{day}", "{mode}", "{pinkie}", "{profile}",
            "{throttle}", "{bar}", "{x}", "{y}", "{twist}", "{rot1}", "{rot2}", "{slider}" };

        public void Start()
        {
            Settings = AppSettings.Load();
            Profiles = Profile.LoadAll();
            if (Profiles.Count == 0)
            {
                var p = new Profile { Name = "Default" };
                p.Save();
                Profiles.Add(p);
            }
            var active = Profiles.FirstOrDefault(p => p.Name == Settings.ActiveProfile) ?? Profiles[0];
            Current = active.Clone();
            Settings.ActiveProfile = Current.Name;
            mouse = new MouseEngine { Source = () => hid };
            UpdateSnapshots();
            mouse.Start();
            try { PrepareDriverFile(); } catch (Exception ex) { LastError = ex.Message; }
            applyDebounce = new System.Windows.Forms.Timer { Interval = 250 };
            applyDebounce.Tick += delegate { applyDebounce.Stop(); ApplyNow(); };
            worker = new Thread(WorkerLoop) { IsBackground = true, Name = "X52 device" };
            worker.Start();
        }

        void Bump() { Interlocked.Increment(ref StateVersion); }

        void Enqueue(Action<X52Driver> a)
        {
            queue.Enqueue(a);
            wake.Set();
        }

        // ---- worker thread ----

        X52Driver driver;

        void WorkerLoop()
        {
            DateTime nextOpen = DateTime.MinValue, nextPresence = DateTime.MinValue, nextShift = DateTime.MinValue, nextDisplay = DateTime.MinValue, nextWatch = DateTime.MinValue;
            while (!stop)
            {
                var now = DateTime.UtcNow;
                try
                {
                    if (driver == null && now >= nextOpen)
                    {
                        nextOpen = now.AddSeconds(1.5);
                        TryConnect();
                    }
                    if (driver != null)
                    {
                        Action<X52Driver> a;
                        while (driver != null && queue.TryDequeue(out a)) Run(a);
                        if (driver != null && now >= nextShift) { nextShift = now.AddMilliseconds(120); Run(PollShift); }
                        if (driver != null && now >= nextDisplay) { nextDisplay = now.AddMilliseconds(200); Run(DisplayTick); }
                        if (driver != null && now >= nextWatch) { nextWatch = now.AddSeconds(3); Run(WatchProfile); }
                        if (driver != null && now >= nextPresence)
                        {
                            nextPresence = now.AddSeconds(2);
                            if (X52Driver.FindPath() == null) Disconnect("Device unplugged");
                        }
                    }
                    else
                    {
                        Action<X52Driver> a;
                        while (queue.TryDequeue(out a)) { } // nothing to talk to; state is re-sent on connect
                    }
                }
                catch (Exception ex) { LastError = ex.Message; Bump(); }
                wake.WaitOne(40);
            }
            Disconnect(null);
        }

        void Run(Action<X52Driver> a)
        {
            try { a(driver); }
            catch (X52Exception ex)
            {
                LastError = ex.Message;
                if (ex.IsUsbCommand) Interlocked.Exchange(ref usbRefusedTicks, DateTime.Now.Ticks);
                Bump();
                if (X52Driver.FindPath() == null) Disconnect("Device unplugged");
            }
        }

        void TryConnect()
        {
            var d = X52Driver.TryOpen();
            if (d == null) return;
            driver = d;
            try
            {
                driver.StopCplMode();
                PollShift(driver); // before our profile load blanks the shift state until the next input report
                Model = driver.Model;
                DriverVersion = driver.DriverVersion;
                DevicePath = driver.Path;
                Connected = true;
                LastError = "";
                sentLines = new string[3];
                sentShift = null;
                lastClockSync = DateTime.MinValue;
                var h = new HidInput();
                if (h.Start()) hid = h; else h.Dispose();
                string file = pendingDriverFile;
                if (file != null) ApplyProfileOnWorker(file);
                ApplyBrightnessOnWorker();
                ClockTick(true);
            }
            catch (X52Exception ex) { LastError = ex.Message; }
            Bump();
        }

        void Disconnect(string reason)
        {
            if (hid != null) { hid.Dispose(); hid = null; }
            if (driver != null) { driver.Dispose(); driver = null; }
            if (Connected && reason != null) LastError = reason;
            Connected = false;
            Shift = null;
            Bump();
        }

        void PollShift(X52Driver d)
        {
            // Right after a profile load the driver reports no shift until the next input report; keep the last one.
            var g = d.CurrentShift();
            if (g == Guid.Empty && Shift != null) return;
            var s = X52Layout.ShiftByGuid(g);
            if (s != Shift) { Shift = s; Bump(); }
        }

        // Always called on the UI thread, which owns Current; the worker only ever sees the finished file path.
        volatile string pendingDriverFile;
        string PrepareDriverFile()
        {
            return pendingDriverFile = Current.WriteDriverFile();
        }

        // Logitech's X52_Profiler can load its own profile when the stick is replugged; put ours back.
        bool wantOurProfile = true;
        string appliedPath;
        void WatchProfile(X52Driver d)
        {
            if (!wantOurProfile || appliedPath == null) return;
            string active = d.ActiveProfilePath();
            if (string.Equals(active, appliedPath, StringComparison.OrdinalIgnoreCase)) return;
            LastError = "Another program replaced the driver profile; re-applied yours";
            ApplyProfileOnWorker(appliedPath);
        }

        void ApplyProfileOnWorker(string path)
        {
            try
            {
                driver.SetProfile(path);
                appliedPath = path;
                wantOurProfile = true;
                AppliedOk = true;
                DriverProfile = driver.ActiveProfilePath();
                sentLines = new string[3]; // the driver may redraw the MFD on profile changes
                sentShift = null;
            }
            catch (X52Exception ex)
            {
                AppliedOk = false;
                LastError = "Profile rejected by driver: " + ex.Message;
            }
            Bump();
        }

        void ApplyBrightnessOnWorker()
        {
            var ds = Current.Display;
            driver.SetMfdBrightness(ds.MfdBrightness * 128 / 100);
            driver.SetLedBrightness(ds.LedBrightness * 128 / 100);
        }

        void ClockTick(bool force)
        {
            var ds = Current.Display;
            if (!ds.SyncClock) return;
            var now = DateTime.Now;
            if (!force && (now - lastClockSync).TotalMinutes < 10 && now.Second != 0) return;
            if (!force && (now - lastClockSync).TotalSeconds < 50) return;
            lastClockSync = now;
            driver.SetClock1(now.Hour, now.Minute, ds.Clock24);
            driver.SetClockOffset(2, ZoneOffset(ds.Clock2Zone, now), ds.Clock2_24);
            driver.SetClockOffset(3, ZoneOffset(ds.Clock3Zone, now), ds.Clock3_24);
            int yy = now.Year % 100;
            switch (ds.DateFormat)
            {
                case "MMDDYY": driver.SetDate(now.Month, now.Day, yy); break;
                case "YYMMDD": driver.SetDate(yy, now.Month, now.Day); break;
                default: driver.SetDate(now.Day, now.Month, yy); break;
            }
        }

        static int ZoneOffset(string zoneId, DateTime localNow)
        {
            try
            {
                var tz = string.IsNullOrEmpty(zoneId) ? TimeZoneInfo.Utc : TimeZoneInfo.FindSystemTimeZoneById(zoneId);
                var utc = localNow.ToUniversalTime();
                return (int)(tz.GetUtcOffset(utc) - TimeZoneInfo.Local.GetUtcOffset(utc)).TotalMinutes;
            }
            catch (Exception) { return 0; }
        }

        void DisplayTick(X52Driver d)
        {
            ClockTick(false);
            var snap = display;
            if (snap == null) return;
            var lines = Render(snap, Input, Shift);
            // At most one line per tick, round-robin, to keep USB traffic sparse (see X52Driver.MinGapMs).
            for (int k = 0; k < 3; k++)
            {
                int i = (nextLine + k) % 3;
                if (lines[i] == sentLines[i]) continue;
                d.SetLine(i, lines[i]);
                sentLines[i] = lines[i];
                nextLine = (i + 1) % 3;
                break;
            }
            bool shiftOn = snap.ShiftOnPinkie && Shift != null && Shift.Pinkie;
            if (sentShift != shiftOn)
            {
                d.SetShiftIndicator(shiftOn);
                sentShift = shiftOn;
            }
        }

        // ---- MFD templates ----

        static string[] Render(DisplaySnapshot s, InputState input, ShiftDef shift)
        {
            var res = new string[3];
            for (int i = 0; i < 3; i++)
            {
                string t = Expand(s.Lines[i] ?? "", s, input, shift);
                if (t.Length > MfdText.Width) t = t.Substring(0, MfdText.Width);
                int pad = MfdText.Width - t.Length;
                if (s.Align[i] == 1) t = new string(' ', pad / 2) + t;
                else if (s.Align[i] == 2) t = new string(' ', pad) + t;
                res[i] = MfdText.Fit(t);
            }
            return res;
        }

        static string Expand(string t, DisplaySnapshot s, InputState input, ShiftDef shift)
        {
            if (t.IndexOf('{') < 0) return t;
            var now = DateTime.Now;
            var inv = CultureInfo.InvariantCulture;
            string date;
            switch (s.DateFormat)
            {
                case "MMDDYY": date = now.ToString("MM/dd/yy", inv); break;
                case "YYMMDD": date = now.ToString("yy/MM/dd", inv); break;
                default: date = now.ToString("dd/MM/yy", inv); break;
            }
            var sb = new StringBuilder(t);
            sb.Replace("{time12}", now.ToString("h:mm tt", inv));
            sb.Replace("{time}", now.ToString("HH:mm", inv));
            sb.Replace("{sec}", now.ToString("HH:mm:ss", inv));
            sb.Replace("{date}", date);
            sb.Replace("{day}", now.ToString("ddd", inv).ToUpperInvariant());
            sb.Replace("{mode}", shift != null ? "MODE " + shift.Mode : "MODE -");
            sb.Replace("{pinkie}", shift != null && shift.Pinkie ? " +P" : "");
            sb.Replace("{profile}", s.ProfileName ?? "");
            sb.Replace("{throttle}", Pct(input, 0x32, false));
            sb.Replace("{x}", Pct(input, 0x30, true));
            sb.Replace("{y}", Pct(input, 0x31, true));
            sb.Replace("{twist}", Pct(input, 0x35, true));
            sb.Replace("{rot1}", Pct(input, 0x33, false));
            sb.Replace("{rot2}", Pct(input, 0x34, false));
            sb.Replace("{slider}", Pct(input, 0x36, false));
            if (t.Contains("{bar}"))
            {
                double v = input != null ? input.Norm(1, 0x32) : -1;
                int n = v < 0 ? 0 : (int)Math.Round(v * 10);
                sb.Replace("{bar}", "[" + new string('=', n) + new string(' ', 10 - n) + "]");
            }
            return sb.ToString();
        }

        static string Pct(InputState input, int usage, bool centered)
        {
            double v = input != null ? input.Norm(1, usage) : -1;
            if (v < 0) return "--";
            return centered ? ((int)Math.Round((v * 2 - 1) * 100)).ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%"
                            : ((int)Math.Round(v * 100)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        public string[] PreviewLines()
        {
            var snap = display;
            return snap == null ? new[] { "", "", "" } : Render(snap, Input, Shift);
        }

        // ---- UI-facing operations ----

        public void UpdateSnapshots()
        {
            var ds = Current.Display;
            display = new DisplaySnapshot
            {
                Lines = ds.Lines.Take(3).ToArray(),
                Align = ds.Align.Take(3).ToArray(),
                ProfileName = Current.Name,
                DateFormat = ds.DateFormat,
                ShiftOnPinkie = ds.ShiftOnPinkie,
            };
            if (mouse != null) mouse.Config = MouseConfig.From(Current);
        }

        // Call after any edit. Curves and mouse settings are pushed to the driver shortly after the last change.
        public void Edited(bool affectsDriver)
        {
            Dirty = true;
            UpdateSnapshots();
            if (affectsDriver && Settings.LiveApply) ScheduleApply();
            Bump();
        }

        void ScheduleApply()
        {
            applyDebounce.Stop();
            applyDebounce.Start();
        }

        public void ApplyNow()
        {
            string path;
            try { path = PrepareDriverFile(); }
            catch (Exception ex) { LastError = ex.Message; Bump(); return; }
            Enqueue(d => ApplyProfileOnWorker(path));
        }

        public void ApplyBrightness() { Enqueue(d => ApplyBrightnessOnWorker()); }
        public void SyncClockNow() { Enqueue(d => ClockTick(true)); }
        public void RefreshDisplay() { Enqueue(d => { sentLines = new string[3]; sentShift = null; }); }

        public void RestoreLogitechDefault()
        {
            Enqueue(d =>
            {
                d.ClearProfile();
                wantOurProfile = false;
                AppliedOk = false;
                DriverProfile = d.ActiveProfilePath();
                Bump();
            });
        }

        public void Save()
        {
            Current.Save();
            var stored = Current.Clone();
            int i = Profiles.FindIndex(p => p.Name == Current.Name);
            if (i >= 0) Profiles[i] = stored; else Profiles.Add(stored);
            Dirty = false;
            Settings.ActiveProfile = Current.Name;
            Settings.Save();
            Bump();
        }

        public void Revert()
        {
            var stored = Profiles.FirstOrDefault(p => p.Name == Current.Name);
            if (stored != null) Switch(stored.Name);
        }

        public void Switch(string name)
        {
            var p = Profiles.FirstOrDefault(x => x.Name == name);
            if (p == null) return;
            Current = p.Clone();
            Dirty = false;
            Settings.ActiveProfile = name;
            Settings.Save();
            UpdateSnapshots();
            ApplyNow();
            ApplyBrightness();
            SyncClockNow();
            Bump();
        }

        public string UniqueName(string baseName)
        {
            string n = baseName;
            for (int i = 2; Profiles.Any(p => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)); i++) n = baseName + " " + i;
            return n;
        }

        public void CreateProfile(Profile p)
        {
            p.Name = UniqueName(p.Name);
            p.Save();
            Profiles.Add(p.Clone());
            Profiles = Profiles.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            Switch(p.Name);
        }

        public void RenameCurrent(string newName)
        {
            newName = newName.Trim();
            if (newName.Length == 0 || newName == Current.Name) return;
            newName = UniqueName(newName);
            string old = Current.Name;
            try { File.Delete(Profile.FileFor(old)); } catch (Exception) { }
            Profiles.RemoveAll(p => p.Name == old);
            Current.Name = newName;
            Save();
            Profiles = Profiles.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            UpdateSnapshots();
            ApplyNow();
        }

        public void DeleteCurrent()
        {
            if (Profiles.Count <= 1) return;
            string old = Current.Name;
            try { File.Delete(Profile.FileFor(old)); } catch (Exception) { }
            Profiles.RemoveAll(p => p.Name == old);
            Switch(Profiles[0].Name);
        }

        public void SetStartWithWindows(bool on)
        {
            Settings.StartWithWindows = on;
            Settings.Save();
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                if (on) k.SetValue("X52Control", "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --tray");
                else k.DeleteValue("X52Control", false);
            }
        }

        public void Dispose()
        {
            stop = true;
            wake.Set();
            if (worker != null) worker.Join(2000);
            if (mouse != null) mouse.Dispose();
            if (applyDebounce != null) applyDebounce.Dispose();
        }
    }
}
