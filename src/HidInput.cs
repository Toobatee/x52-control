using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace X52Control
{
    // Snapshot of the joystick as games see it (i.e. after the driver applied the profile).
    public class InputState
    {
        public readonly Dictionary<ushort, int> Values = new Dictionary<ushort, int>(); // key = page << 8 | usage
        public readonly Dictionary<ushort, int> Max = new Dictionary<ushort, int>();
        public readonly HashSet<int> Buttons = new HashSet<int>();
        public int Hat = -1; // 0..7 clockwise from up, -1 centred
        public long Sequence;

        public static ushort Key(int page, int usage) { return (ushort)((page << 8) | usage); }

        // 0..1, or -1 when the axis is unknown.
        public double Norm(int page, int usage)
        {
            int v, m;
            ushort k = Key(page, usage);
            if (!Values.TryGetValue(k, out v) || !Max.TryGetValue(k, out m) || m <= 0) return -1;
            return (double)v / m;
        }
    }

    // Reads HID input reports on a background thread.
    public sealed class HidInput : IDisposable
    {
        public static readonly Guid HidInterface = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

        SafeFileHandle handle;
        IntPtr preparsed;
        Native.HIDP_VALUE_CAPS[] valueCaps;
        int reportLength;
        Thread thread;
        volatile bool stop;
        volatile InputState latest;
        public bool Running { get { return thread != null && thread.IsAlive; } }
        public InputState Latest { get { return latest; } }

        // Press counters catch short taps (e.g. scroll-wheel detents) that a snapshot poll could miss.
        readonly int[] presses = new int[64];
        HashSet<int> prevButtons;
        public int Presses(int button) { return Thread.VolatileRead(ref presses[button]); }

        public static string FindPath()
        {
            foreach (var p in Native.Interfaces(HidInterface))
            {
                string lp = p.ToLowerInvariant();
                foreach (var id in X52Driver.SupportedIds)
                    if (lp.Contains(id)) return p;
            }
            return null;
        }

        public bool Start()
        {
            string path = FindPath();
            if (path == null) return false;
            handle = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                // Some setups only allow read access to game controllers.
                handle = Native.CreateFile(path, Native.GENERIC_READ, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                    IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (handle.IsInvalid) return false;
            }
            if (!Native.HidD_GetPreparsedData(handle, out preparsed)) { handle.Dispose(); return false; }
            Native.HIDP_CAPS caps;
            Native.HidP_GetCaps(preparsed, out caps);
            reportLength = caps.InputReportByteLength;
            ushort n = caps.NumberInputValueCaps;
            valueCaps = new Native.HIDP_VALUE_CAPS[n];
            Native.HidP_GetValueCaps(0, valueCaps, ref n, preparsed);
            stop = false;
            thread = new Thread(Loop) { IsBackground = true, Name = "X52 HID reader" };
            thread.Start();
            return true;
        }

        void Loop()
        {
            // The OVERLAPPED block and the report buffer live in unmanaged memory so the kernel can write to them
            // while the read is pending.
            IntPtr ev = Native.CreateEvent(IntPtr.Zero, true, false, null);
            int ovSize = Marshal.SizeOf(typeof(Native.NativeOverlapped));
            IntPtr ov = Marshal.AllocHGlobal(ovSize);
            IntPtr nbuf = Marshal.AllocHGlobal(reportLength);
            var buf = new byte[reportLength];
            long seq = 0;
            try
            {
                while (!stop)
                {
                    Marshal.StructureToPtr(new Native.NativeOverlapped { EventHandle = ev }, ov, false);
                    int got = 0;
                    if (!Native.ReadFile(handle, nbuf, reportLength, IntPtr.Zero, ov))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != 997) break; // ERROR_IO_PENDING
                        while (!stop && Native.WaitForSingleObject(ev, 200) != 0) { }
                        if (stop) { Native.CancelIoEx(handle, IntPtr.Zero); Native.GetOverlappedResult(handle, ov, out got, true); break; }
                    }
                    if (!Native.GetOverlappedResult(handle, ov, out got, true)) break;
                    if (got > 0)
                    {
                        Marshal.Copy(nbuf, buf, 0, Math.Min(got, reportLength));
                        var s = Parse(buf, got, ++seq);
                        foreach (int b in s.Buttons)
                            if (b < presses.Length && (prevButtons == null || !prevButtons.Contains(b))) Interlocked.Increment(ref presses[b]);
                        prevButtons = s.Buttons;
                        latest = s;
                    }
                }
            }
            catch (Exception) { }
            finally
            {
                Native.CloseHandle(ev);
                Marshal.FreeHGlobal(ov);
                Marshal.FreeHGlobal(nbuf);
            }
        }

        InputState Parse(byte[] rep, int len, long seq)
        {
            var s = new InputState { Sequence = seq };
            foreach (var v in valueCaps)
            {
                uint val;
                if (Native.HidP_GetUsageValue(0, v.UsagePage, 0, v.UsageMin, out val, preparsed, rep, len) != 0x110000) continue;
                if (v.UsagePage == 1 && v.UsageMin == 0x39)
                {
                    s.Hat = (val >= v.LogicalMin && val <= v.LogicalMax) ? (int)(val - v.LogicalMin) : -1;
                    continue;
                }
                ushort k = InputState.Key(v.UsagePage, v.UsageMin);
                s.Values[k] = (int)val - v.LogicalMin;
                s.Max[k] = v.LogicalMax - v.LogicalMin;
            }
            var us = new ushort[64];
            int ul = us.Length;
            if (Native.HidP_GetUsages(0, 9, 0, us, ref ul, preparsed, rep, len) == 0x110000)
                for (int i = 0; i < ul; i++) s.Buttons.Add(us[i]);
            return s;
        }

        public void Dispose()
        {
            stop = true;
            if (thread != null) thread.Join(1000);
            if (preparsed != IntPtr.Zero) { Native.HidD_FreePreparsedData(preparsed); preparsed = IntPtr.Zero; }
            if (handle != null) handle.Dispose();
        }
    }
}
