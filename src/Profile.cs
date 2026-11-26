using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace X52Control
{
    public class AxisDef
    {
        public int Usage;          // HID generic-desktop usage
        public string Name, Short;
        public bool DefaultCentered;
        public string DriverName;  // name used in the stock Logitech profile
        public AxisDef(int usage, string name, string shortName, bool centered, string driverName)
        {
            Usage = usage; Name = name; Short = shortName; DefaultCentered = centered; DriverName = driverName;
        }
        public uint Hid { get { return 0x00010000u | (uint)Usage; } }
    }

    public class ShiftDef
    {
        public string Id, Name;
        public Guid Guid;
        public string Fallback;
        public int[] Buttons;
        public bool Pinkie { get { return Id.EndsWith("P"); } }
        public int Mode { get { return Id[1] - '0'; } }
        public ShiftDef(string id, string name, string guid, string fallback, params int[] buttons)
        {
            Id = id; Name = name; Guid = new Guid(guid); Fallback = fallback; Buttons = buttons;
        }
    }

    public static class X52Layout
    {
        public static readonly AxisDef[] Axes =
        {
            new AxisDef(0x30, "Stick X (roll)", "X", true, "X Axis"),
            new AxisDef(0x31, "Stick Y (pitch)", "Y", true, "Y Axis"),
            new AxisDef(0x35, "Twist (rudder)", "Twist", true, "Rudder"),
            new AxisDef(0x32, "Throttle", "Throttle", false, "Throttle"),
            new AxisDef(0x33, "Rotary 1", "Rot 1", false, "Rotary 1"),
            new AxisDef(0x34, "Rotary 2", "Rot 2", false, "Rotary 2"),
            new AxisDef(0x36, "Precision slider", "Slider", false, "Precision Slide"),
        };

        // Shift GUIDs match Logitech's stock profile so the driver's state readback stays meaningful.
        public static readonly ShiftDef[] Shifts =
        {
            new ShiftDef("M1", "Mode 1", "cd957a00-26bf-4577-89ff-676166fe3b28", null, 0x18),
            new ShiftDef("M2", "Mode 2", "9fc9dcb2-8bbf-482e-9dd0-c76e22bbc381", "M1", 0x19),
            new ShiftDef("M3", "Mode 3", "e536be07-7569-4d2f-878a-795457b889d7", "M1", 0x1A),
            new ShiftDef("M1P", "Mode 1 + Pinkie", "d056b485-0877-477f-952b-0ba8be61cee7", "M1", 0x18, 0x06),
            new ShiftDef("M2P", "Mode 2 + Pinkie", "1cab9df5-4c24-4b13-b2e5-9a07957bb1fa", "M2", 0x19, 0x06),
            new ShiftDef("M3P", "Mode 3 + Pinkie", "b7522229-9442-4aa0-b7b5-4c120a716742", "M3", 0x1A, 0x06),
        };

        public static ShiftDef Shift(string id) { return Shifts.First(s => s.Id == id); }
        public static ShiftDef ShiftByGuid(Guid g) { return Shifts.FirstOrDefault(s => s.Guid == g); }
        public static AxisDef Axis(int usage) { return Axes.First(a => a.Usage == usage); }

        public static readonly string[] ButtonNames = BuildButtonNames();
        static string[] BuildButtonNames()
        {
            var n = new string[40];
            var map = new Dictionary<int, string>
            {
                {1, "Trigger"}, {15, "Trigger 2"}, {2, "Fire"}, {3, "A"}, {4, "B"}, {5, "C"}, {7, "D"}, {8, "E"}, {6, "Pinkie"},
                {9, "T1"}, {10, "T2"}, {11, "T3"}, {12, "T4"}, {13, "T5"}, {14, "T6"},
                {16, "POV2 Up"}, {17, "POV2 Right"}, {18, "POV2 Down"}, {19, "POV2 Left"},
                {20, "POV3 Up"}, {21, "POV3 Right"}, {22, "POV3 Down"}, {23, "POV3 Left"},
                {24, "Mode 1"}, {25, "Mode 2"}, {26, "Mode 3"}, {27, "MFD Function"}, {28, "MFD Start/Stop"}, {29, "MFD Reset"},
                {30, "Clutch (i)"}, {31, "Mouse Fire"}, {32, "Wheel Click"}, {33, "Wheel Up"}, {34, "Wheel Down"},
            };
            for (int i = 0; i < n.Length; i++) n[i] = map.ContainsKey(i) ? map[i] : "Button " + i;
            return n;
        }
    }

    public class DisplaySettings
    {
        public List<string> Lines { get; set; }
        public List<int> Align { get; set; }        // 0 left, 1 centre, 2 right
        public int MfdBrightness { get; set; }      // percent
        public int LedBrightness { get; set; }
        public bool SyncClock { get; set; }
        public bool Clock24 { get; set; }
        public string Clock2Zone { get; set; }      // TimeZoneInfo id, null = UTC
        public string Clock3Zone { get; set; }
        public bool Clock2_24 { get; set; }
        public bool Clock3_24 { get; set; }
        public string DateFormat { get; set; }      // DDMMYY, MMDDYY, YYMMDD
        public bool ShiftOnPinkie { get; set; }

        public DisplaySettings()
        {
            Lines = new List<string> { "{profile}", "{mode}{pinkie}", "THR {throttle}" };
            Align = new List<int> { 1, 1, 1 };
            MfdBrightness = 80;
            LedBrightness = 80;
            SyncClock = true;
            Clock24 = true;
            Clock2Zone = "UTC";
            Clock3Zone = "Pacific Standard Time";
            Clock2_24 = true;
            Clock3_24 = true;
            DateFormat = "DDMMYY";
            ShiftOnPinkie = true;
        }
    }

    public class Profile
    {
        public string Name { get; set; }
        public Dictionary<string, CurveSettings> Curves { get; set; }   // key: "<shift>:<usage hex>"
        public bool MouseMinistick { get; set; }    // ministick moves the pointer
        public bool MouseButtons { get; set; }      // mouse fire / wheel click act as left / right click (always done by the driver)
        public bool WheelScroll { get; set; }       // throttle wheel scrolls
        public bool MouseClassic { get; set; }      // let Logitech's driver do pointer + wheel instead of X52 Control
        public int MouseSpeed { get; set; }         // classic: driver speed 1..30
        public int PointerSpeed { get; set; }       // smooth: pixels per second at full deflection
        public int PointerCurve { get; set; }       // smooth: response exponent in percent (100 = linear)
        public int PointerDeadzone { get; set; }    // smooth: ministick steps ignored around centre
        public bool PointerInvertY { get; set; }
        public int ScrollAmount { get; set; }       // smooth: percent of a wheel notch per click
        public bool SmoothScroll { get; set; }
        public bool ReverseScroll { get; set; }
        public DisplaySettings Display { get; set; }

        public Profile()
        {
            Name = "Default";
            Curves = new Dictionary<string, CurveSettings>();
            MouseMinistick = true;
            MouseButtons = true;
            WheelScroll = true;
            MouseSpeed = 15;
            PointerSpeed = 700;
            PointerCurve = 200;
            PointerDeadzone = 0;
            ScrollAmount = 100;
            SmoothScroll = true;
            Display = new DisplaySettings();
        }

        public static string Key(string shift, int usage) { return shift + ":" + usage.ToString("X2"); }

        bool DriverWheel { get { return WheelScroll && MouseClassic; } }
        public bool SmoothPointer { get { return MouseMinistick && !MouseClassic; } }
        public bool SmoothWheel { get { return WheelScroll && !MouseClassic; } }

        public CurveSettings Explicit(string shift, int usage)
        {
            CurveSettings c;
            return Curves.TryGetValue(Key(shift, usage), out c) ? c : null;
        }

        // Curve in effect for a shift, following the driver's fallback chain.
        public CurveSettings Effective(string shift, int usage, out string from)
        {
            for (string s = shift; s != null; s = X52Layout.Shift(s).Fallback)
            {
                var c = Explicit(s, usage);
                if (c != null) { from = s; return c; }
            }
            from = null;
            return CurveSettings.Linear(X52Layout.Axis(usage).DefaultCentered);
        }

        public CurveSettings Effective(string shift, int usage)
        {
            string from;
            return Effective(shift, usage, out from);
        }

        public Profile Clone()
        {
            var s = new JavaScriptSerializer();
            return s.Deserialize<Profile>(s.Serialize(this));
        }

        // ---- persistence ----

        public static string ProfileDir
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "X52Control", "Profiles");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string FileFor(string name)
        {
            var safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            return Path.Combine(ProfileDir, safe + ".json");
        }

        public void Save()
        {
            File.WriteAllText(FileFor(Name), new JavaScriptSerializer().Serialize(this), Encoding.UTF8);
        }

        public static Profile Load(string file)
        {
            var p = new JavaScriptSerializer().Deserialize<Profile>(File.ReadAllText(file, Encoding.UTF8));
            if (p.Curves == null) p.Curves = new Dictionary<string, CurveSettings>();
            if (p.Display == null) p.Display = new DisplaySettings();
            while (p.Display.Lines.Count < 3) p.Display.Lines.Add("");
            while (p.Display.Align.Count < 3) p.Display.Align.Add(0);
            return p;
        }

        public static List<Profile> LoadAll()
        {
            var list = new List<Profile>();
            foreach (var f in Directory.GetFiles(ProfileDir, "*.json"))
            {
                try { list.Add(Load(f)); } catch (Exception) { }
            }
            return list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---- driver profile (.pr0) generation ----

        const string Controller = "e81d998b-c604-4d71-be97-35ca01439c7e";
        const string Member = "c7719f41-f667-4514-bbb4-3f38c9e4d05a";
        const string CmdLeft = "7dc57d1d-436a-4cbd-b00c-2a6020b67c65", CmdRight = "d6d668ab-dc2b-4daf-af63-dfd98c234faa",
            CmdScrollDown = "c84f0ec5-50bc-4f85-8a7c-818bd055255b", CmdScrollUp = "fee538b8-6ba8-48ae-9a82-4c46bb3c1476";

        const string Controls = @"      [controls
        [button=0x00090001 name=Trigger]
        [button=0x0009000F name='Second Trigger']
        [button=0x00090002 name=Fire]
        [button=0x00090003 name='Fire A']
        [button=0x00090004 name='Fire B']
        [button=0x00090005 name='Fire C']
        [button=0x00090007 name='Fire D']
        [button=0x00090008 name='Fire E']
        [button=0x00090006 name='Pinkie Switch']
        [button=0x00090009 name='Toggle 1']
        [button=0x0009000A name='Toggle 2']
        [button=0x0009000B name='Toggle 3']
        [button=0x0009000C name='Toggle 4']
        [button=0x0009000D name='Toggle 5']
        [button=0x0009000E name='Toggle 6']
        [button=0x0009001F name='Mouse Fire']
        [button=0x00090020 name='Wheel Button']
        [button=0x00090021 name='Wheel Scroll Down']
        [button=0x00090022 name='Wheel Scroll Up']
        [button=0x0009001E name='Clutch Button']
        [slider=0x00090018 name=Mode
          [button=0x00090018 name='Mode 1' latchable=false]
          [button=0x00090019 name='Mode 2' latchable=false]
          [button=0x0009001A name='Mode 3' latchable=false]]
        [hat=0x00010039 name='POV Hat 1']
        [hat=0x00090010 name='POV Hat 2' way=5]
        [hat=0x00090014 name='POV Hat 3' way=5]
        [axis=0x00010030 name='X Axis']
        [axis=0x00010031 name='Y Axis']
        [axis=0x00010035 name=Rudder]
        [axis=0x00010032 name=Throttle]
        [axis=0x00010033 name='Rotary 1']
        [axis=0x00010034 name='Rotary 2']
        [axis=0x00010036 name='Precision Slide']
        [axis=0x00050024 name='Ministick X Axis']
        [axis=0x00050026 name='Ministick Y Axis']]";

        static string Q(string s)
        {
            s = new string((s ?? "").Where(c => c != '\'' && c != '[' && c != ']' && c >= 0x20).ToArray());
            return "'" + s + "'";
        }

        static string Hex(uint v) { return "0x" + v.ToString("X8", CultureInfo.InvariantCulture); }

        public string ToPr0()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[profile=" + Q(Name) + " version=0x00000003");
            sb.AppendLine("  [controllers");
            sb.AppendLine("    [controller=" + Controller + " group='Flight Control System'");
            sb.AppendLine("      [member=" + Member + " name=X52 shortname=X52]");
            sb.AppendLine(Controls);
            sb.Append("      [shifts");
            foreach (var sh in X52Layout.Shifts)
            {
                sb.AppendLine();
                sb.Append("        [shift=" + sh.Guid.ToString("D") + (sh.Fallback != null ? " fallback=" + X52Layout.Shift(sh.Fallback).Guid.ToString("D") : "") + " name=" + Q(sh.Name));
                sb.AppendLine();
                sb.Append("          [selectionset\n            [buttoncombo");
                foreach (var b in sh.Buttons) sb.Append("\n              [buttonhid=" + Hex(0x00090000u | (uint)b) + "]");
                sb.Append("]]");
                var assign = new List<string>();
                if (sh.Id == "M1")
                {
                    if (MouseButtons)
                    {
                        assign.Add(ButtonCommand(0x1F, "Mouse Fire", CmdLeft));
                        assign.Add(ButtonCommand(0x20, "Wheel Button", CmdRight));
                    }
                    if (DriverWheel)
                    {
                        // 0x21 is pressed when the wheel rolls away from you, 0x22 towards you (see MouseEngine)
                        assign.Add(ButtonCommand(0x21, "Wheel Scroll Down", ReverseScroll ? CmdScrollDown : CmdScrollUp));
                        assign.Add(ButtonCommand(0x22, "Wheel Scroll Up", ReverseScroll ? CmdScrollUp : CmdScrollDown));
                    }
                    if (MouseMinistick && MouseClassic)
                    {
                        uint speed = (uint)Math.Max(1, Math.Min(30, MouseSpeed));
                        assign.Add("            [axis=0x00050024 name='Ministick X Axis' role=mouse-x\n              [mouse-x=" + Hex(speed) + "]]");
                        assign.Add("            [axis=0x00050026 name='Ministick Y Axis' role=mouse-y\n              [mouse-y=" + Hex(speed) + "]]");
                    }
                }
                foreach (var ax in X52Layout.Axes)
                {
                    var c = Explicit(sh.Id, ax.Usage);
                    if (c == null || (sh.Fallback == null && c.IsLinear)) continue;
                    var pa = new StringBuilder();
                    pa.Append("            [axis=" + Hex(ax.Hid) + " name=" + Q(ax.DriverName) + " envelope=points\n              [points");
                    foreach (var p in c.BuildPoints())
                        pa.Append("\n                [point input=" + Hex((uint)CurveSettings.To16(p.X)) + " output=" + Hex((uint)CurveSettings.To16(p.Y)) + "]");
                    pa.Append("]]");
                    assign.Add(pa.ToString());
                }
                if (assign.Count > 0)
                {
                    sb.AppendLine();
                    sb.Append("          [assignments\n" + string.Join("\n", assign) + "]");
                }
                sb.Append("]");
            }
            sb.AppendLine("]]]");
            var cmds = new List<string>();
            if (MouseButtons)
            {
                cmds.Add(MouseCommand(CmdLeft, "Left Mouse Button", 0x09, 0x01, 1));
                cmds.Add(MouseCommand(CmdRight, "Right Mouse Button", 0x09, 0x02, 1));
            }
            if (DriverWheel)
            {
                cmds.Add(MouseCommand(CmdScrollDown, "Scroll Down", 0x01, 0x38, 0xFF));
                cmds.Add(MouseCommand(CmdScrollUp, "Scroll Up", 0x01, 0x38, 0x01));
            }
            if (cmds.Count > 0) sb.AppendLine("  [commands\n" + string.Join("\n", cmds) + "]");
            sb.Append("]");
            return sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        static string ButtonCommand(int usage, string name, string cmd)
        {
            return "            [button=" + Hex(0x00090000u | (uint)usage) + " name=" + Q(name) + " role=bands\n              [bands\n                [band]\n                [band=0x00000001 command=" + cmd + "]]]";
        }

        static string MouseCommand(string guid, string name, uint page, uint usage, uint value)
        {
            return "    [actioncommand=" + guid + " name=" + Q(name) + "\n      [actionblock\n        [action device=mouse usage=" + Hex(usage) + " page=" + Hex(page) + " value=" + Hex(value) + "]]]";
        }

        // Writes the driver profile to disk. The driver reads the file from kernel mode during the IOCTL,
        // so we alternate between two files to never rewrite one that might still be being parsed.
        static int slot;
        public string WriteDriverFile()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "X52Control", "driver");
            Directory.CreateDirectory(dir);
            slot ^= 1;
            var path = Path.Combine(dir, "active_" + slot + ".pr0");
            File.WriteAllText(path, ToPr0(), new UnicodeEncoding(false, true));
            return path;
        }
    }
}
