using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace X52Control
{
    public class X52Exception : Exception
    {
        public uint Code;
        public X52Exception(string msg) : base(msg) { }
        // The device refused a USB command: the moment the stick can drop its link and re-centre.
        public bool IsUsbCommand { get { return Code == X52Driver.VendorOutCode; } }
    }

    // Talks to Logitech's "ST Programmable" HID filter driver (SaiK075C.sys) through its device interface.
    // Everything here was recovered from Sd.Devices.dll (TorontoDevice / SaitekDevice) and verified on hardware:
    //   - profile IOCTLs take a *file path*; the kernel driver reads and parses the .pr0 itself
    //   - vendor IOCTLs are forwarded as USB control transfers (bmRequestType 0x40, bRequest 0x91)
    public sealed class X52Driver : IDisposable
    {
        public static readonly Guid ProgrammingInterface = new Guid("0C244C6F-2C78-4F0C-A036-8DB0E9012B27");
        public static readonly string[] SupportedIds = { "vid_06a3&pid_075c", "vid_06a3&pid_0255", "vid_06a3&pid_0762" };

        // CTL_CODE(FILE_DEVICE_UNKNOWN, fn, METHOD_BUFFERED, FILE_ANY_ACCESS)
        static uint Ctl(uint fn) { return (0x22u << 16) | (fn << 2); }
        static readonly uint IoctlSetProfile = Ctl(0xA00), IoctlGetProfile = Ctl(0xA01), IoctlClear = Ctl(0xA02), IoctlActivate = Ctl(0xA03),
            IoctlGetVersion = Ctl(0xA08), IoctlIsProfileActive = Ctl(0xA0A), IoctlStopCpl = Ctl(0xA0C), IoctlShiftState = Ctl(0xA12),
            IoctlVendorOut = Ctl(0xAF3);
        public static uint VendorOutCode { get { return IoctlVendorOut; } }

        const byte VendorRequest = 0x91;
        public const ushort MfdLine1 = 0xD1, MfdLine2 = 0xD2, MfdLine3 = 0xD4, MfdClear = 0x08;
        public const ushort MfdBrightness = 0xB1, LedBrightness = 0xB2, Blink = 0xB4, ShiftIndicator = 0xFD;
        public const ushort Clock1 = 0xC0, Clock2Offset = 0xC1, Clock3Offset = 0xC2, DateDayMonth = 0xC4, DateYear = 0xC8;

        readonly SafeFileHandle handle;
        readonly object ioLock = new object();
        public string Path { get; private set; }
        public string Model { get; private set; }

        X52Driver(SafeFileHandle h, string path)
        {
            handle = h;
            Path = path;
            string p = path.ToLowerInvariant();
            Model = p.Contains("pid_0762") ? "X52 Pro" : "X52 H.O.T.A.S.";
        }

        public static string FindPath()
        {
            foreach (var p in Native.Interfaces(ProgrammingInterface))
            {
                string lp = p.ToLowerInvariant();
                foreach (var id in SupportedIds)
                    if (lp.Contains(id)) return p;
            }
            return null;
        }

        public static X52Driver TryOpen()
        {
            string path = FindPath();
            if (path == null) return null;
            var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid) return null;
            return new X52Driver(h, path);
        }

        public void Dispose() { handle.Dispose(); }

        byte[] Ioctl(uint code, byte[] input, int outSize)
        {
            var o = new byte[outSize];
            int ret;
            lock (ioLock)
            {
                if (!Native.DeviceIoControl(handle, code, input, input == null ? 0 : input.Length, o, outSize, out ret, IntPtr.Zero))
                {
                    int e = Marshal.GetLastWin32Error();
                    throw new X52Exception(string.Format("Driver call 0x{0:X} failed: {1}", code, new Win32Exception(e).Message)) { Code = code };
                }
            }
            if (ret != outSize) Array.Resize(ref o, ret);
            return o;
        }

        // ---- driver / profile engine ----

        public string DriverVersion
        {
            get
            {
                var o = Ioctl(IoctlGetVersion, null, 16);
                if (o.Length < 16) return "?";
                return string.Format("{0}.{1}.{2}.{3}", BitConverter.ToUInt32(o, 0), BitConverter.ToUInt32(o, 4), BitConverter.ToUInt32(o, 8), BitConverter.ToUInt32(o, 12));
            }
        }

        public Guid CurrentShift()
        {
            var o = Ioctl(IoctlShiftState, null, 16);
            return o.Length == 16 ? new Guid(o) : Guid.Empty;
        }

        public bool IsCustomProfileActive()
        {
            var o = Ioctl(IoctlIsProfileActive, null, 4);
            return o.Length == 4 && (o[0] | o[1] | o[2] | o[3]) != 0;
        }

        public string ActiveProfilePath()
        {
            var active = Ioctl(IoctlIsProfileActive, null, 4);
            var inp = new byte[] { 0, 0, 0, 1, active[0], active[1], active[2], active[3] };
            var o = Ioctl(IoctlGetProfile, inp, 1024);
            if (o.Length <= 6) return "";
            return Encoding.Unicode.GetString(o, 6, o.Length - 6).TrimEnd('\0', ' ');
        }

        // Loads a .pr0 profile (UTF-16LE text) from disk into the driver and activates it.
        public void SetProfile(string fullPath)
        {
            var str = Encoding.Unicode.GetBytes(fullPath);
            var inp = new byte[12 + str.Length];
            inp[3] = 1;
            inp[4] = inp[5] = inp[6] = inp[7] = 0xFF;
            Array.Copy(str, 0, inp, 10, str.Length);
            var id = Ioctl(IoctlSetProfile, inp, 4);
            if (id.Length < 4) throw new X52Exception("Driver rejected the profile");
            Ioctl(IoctlActivate, new byte[] { 0, 0, 0, 1, id[0], id[1], id[2], id[3] }, 4);
        }

        // Drops any custom profile; the driver falls back to its registry default (System32\SaiD075C.pr0).
        public void ClearProfile()
        {
            Ioctl(IoctlClear, new byte[] { 0, 0, 0, 1, 0xFF, 0xFF, 0xFF, 0xFF }, 0);
        }

        // "Control panel mode" bypasses the profile engine and survives process exit, so always make sure it is off.
        public void StopCplMode()
        {
            Ioctl(IoctlStopCpl, null, 0);
        }

        // ---- USB vendor commands (MFD, clock, brightness) ----

        // Measured on the hardware: back-to-back vendor commands starve the throttle's link to the stick, and the
        // stick then reboots and re-centres on whatever position it's in. A gap between commands prevents it.
        public static int MinGapMs = 6;
        readonly System.Diagnostics.Stopwatch sinceLast = System.Diagnostics.Stopwatch.StartNew();

        public void VendorOut(ushort index, ushort value)
        {
            var buf = new byte[] { VendorRequest, (byte)value, (byte)(value >> 8), (byte)index, (byte)(index >> 8) };
            lock (ioLock)
            {
                long wait = MinGapMs - sinceLast.ElapsedMilliseconds;
                if (wait > 0) System.Threading.Thread.Sleep((int)wait);
                try { Ioctl(IoctlVendorOut, buf, 0); }
                finally { sinceLast.Restart(); }
            }
        }

        public static ushort LineIndex(int line) { return line == 0 ? MfdLine1 : line == 1 ? MfdLine2 : MfdLine3; }

        // Writes one of the three 16-character MFD lines.
        public void SetLine(int line, string text)
        {
            var bytes = MfdText.Encode(text);
            ushort idx = LineIndex(line);
            lock (ioLock)
            {
                VendorOut((ushort)(idx | MfdClear), 0);
                for (int i = 0; i < bytes.Length; i += 2)
                    VendorOut(idx, (ushort)(bytes[i] | (bytes[i + 1] << 8)));
            }
        }

        // 0..128
        public void SetMfdBrightness(int v) { VendorOut(MfdBrightness, (ushort)Math.Max(0, Math.Min(128, v))); }
        public void SetLedBrightness(int v) { VendorOut(LedBrightness, (ushort)Math.Max(0, Math.Min(128, v))); }
        public void SetShiftIndicator(bool on) { VendorOut(ShiftIndicator, (ushort)(on ? 0x51 : 0x50)); }
        public void SetBlink(bool on) { VendorOut(Blink, (ushort)(on ? 0x51 : 0x50)); }

        public void SetClock1(int hour, int minute, bool h24)
        {
            VendorOut(Clock1, (ushort)((h24 ? 0x8000 : 0) | (hour << 8) | minute));
        }

        // Clocks 2 and 3 are stored as a signed minute offset from clock 1 (sign-magnitude, 10 bits).
        public void SetClockOffset(int clock, int offsetMinutes, bool h24)
        {
            int mag = Math.Min(1023, Math.Abs(offsetMinutes));
            ushort v = (ushort)((h24 ? 0x8000 : 0) | (offsetMinutes < 0 ? 0x400 : 0) | mag);
            VendorOut(clock == 2 ? Clock2Offset : Clock3Offset, v);
        }

        // The MFD shows three two-digit date fields in this order.
        public void SetDate(int field1, int field2, int field3)
        {
            VendorOut(DateDayMonth, (ushort)((field2 << 8) | field1));
            VendorOut(DateYear, (ushort)field3);
        }
    }

    public static class MfdText
    {
        public const int Width = 16;

        // The MFD character ROM matches ASCII for printable characters; anything else becomes '?'.
        public static byte[] Encode(string text)
        {
            var b = new byte[Width];
            text = Fit(text);
            for (int i = 0; i < Width; i++)
            {
                char c = text[i];
                b[i] = (byte)(c >= 0x20 && c < 0x7F ? c : '?');
            }
            return b;
        }

        public static string Fit(string text)
        {
            text = (text ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in text)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c);
            }
            string s = sb.ToString();
            if (s.Length > Width) s = s.Substring(0, Width);
            return s.PadRight(Width);
        }
    }
}
