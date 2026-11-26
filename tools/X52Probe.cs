using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Probe for the Logitech/Saitek X52 kernel driver interfaces.
class X52Probe
{
    const uint DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, int size, out int required, IntPtr devInfo);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr ov);

    static uint Ctl(uint fn) { return (0x22u << 16) | (fn << 2); }

    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
            NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices, NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_VALUE_CAPS
    {
        public ushort UsagePage; public byte ReportID; public byte IsAlias; public ushort BitField; public ushort LinkCollection;
        public ushort LinkUsage, LinkUsagePage; public byte IsRange, IsStringRange, IsDesignatorRange, IsAbsolute, HasNull, Reserved;
        public ushort BitSize, ReportCount;
        public ushort R0, R1, R2, R3, R4;
        public uint UnitsExp, Units; public int LogicalMin, LogicalMax, PhysicalMin, PhysicalMax;
        public ushort UsageMin, UsageMax, StringMin, StringMax, DesignatorMin, DesignatorMax, DataIndexMin, DataIndexMax;
    }

    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, [Out] HIDP_VALUE_CAPS[] caps, ref ushort len, IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, byte[] report, int len);
    [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref int len, IntPtr pp, byte[] report, int rlen);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, out int read, IntPtr ov);

    static readonly Guid HidGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

    public static void HidDump(int count, int intervalMs)
    {
        string path = null;
        foreach (var p in Interfaces(HidGuid)) if (p.IndexOf("vid_06a3", StringComparison.OrdinalIgnoreCase) >= 0) path = p;
        using (var h = Open(path))
        {
            IntPtr pp;
            HidD_GetPreparsedData(h, out pp);
            HIDP_CAPS caps;
            HidP_GetCaps(pp, out caps);
            ushort n = caps.NumberInputValueCaps;
            var vc = new HIDP_VALUE_CAPS[n];
            HidP_GetValueCaps(0, vc, ref n, pp);
            Console.WriteLine("InputReportLen={0} values={1} buttonCaps={2}", caps.InputReportByteLength, n, caps.NumberInputButtonCaps);
            foreach (var v in vc)
                Console.WriteLine("  page=0x{0:X2} usage=0x{1:X2} bits={2} logical={3}..{4}", v.UsagePage, v.UsageMin, v.BitSize, v.LogicalMin, v.LogicalMax);
            var rep = new byte[caps.InputReportByteLength];
            for (int i = 0; i < count; i++)
            {
                int read;
                if (!ReadFile(h, rep, rep.Length, out read, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
                var sb = new StringBuilder();
                foreach (var v in vc)
                {
                    uint val;
                    HidP_GetUsageValue(0, v.UsagePage, 0, v.UsageMin, out val, pp, rep, read);
                    sb.AppendFormat("{0:X2}={1,-5} ", v.UsageMin, val);
                }
                var us = new ushort[64]; int ul = us.Length;
                HidP_GetUsages(0, 9, 0, us, ref ul, pp, rep, read);
                sb.Append("btn:");
                for (int k = 0; k < ul; k++) sb.Append(us[k]).Append(',');
                Console.WriteLine(sb.ToString() + "  raw=" + Hex(rep));
                if (intervalMs > 0) System.Threading.Thread.Sleep(intervalMs);
            }
            HidD_FreePreparsedData(pp);
        }
    }

    public static List<string> Interfaces(Guid g)
    {
        var res = new List<string>();
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) return res;
        try
        {
            for (int i = 0; ; i++)
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                int req;
                SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal(req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero))
                        res.Add(Marshal.PtrToStringUni(buf + 4));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return res;
    }

    static SafeFileHandle Open(string path)
    {
        var h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateFile " + path);
        return h;
    }

    static byte[] Ioctl(SafeFileHandle h, uint code, byte[] input, int outSize)
    {
        var o = new byte[outSize];
        int ret;
        if (!DeviceIoControl(h, code, input, input == null ? 0 : input.Length, o, outSize, out ret, IntPtr.Zero))
            { int e = Marshal.GetLastWin32Error(); throw new Exception(string.Format("IOCTL 0x{0:X} err={1} ({2})", code, e, new Win32Exception(e).Message)); }
        Array.Resize(ref o, ret);
        return o;
    }

    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", " "); }

    static void VendorOut(SafeFileHandle h, byte req, ushort value, ushort index)
    {
        var buf = new byte[] { req, (byte)value, (byte)(value >> 8), (byte)index, (byte)(index >> 8) };
        Ioctl(h, Ctl(0xAF3), buf, 0);
    }

    static readonly Guid Toronto = new Guid("0C244C6F-2C78-4F0C-A036-8DB0E9012B27");

    static void Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "enum";
        if (cmd == "enum")
        {
            var guids = new[] { "0C244C6F-2C78-4F0C-A036-8DB0E9012B27", "DAF1A7EE-68B2-4757-829E-C3E9226EA2DF", "19D936F8-BAC2-4636-82B7-BC2C35F33F2A",
                "0040FD64-C5F1-49e3-A3EB-38E7B3AB3B3C", "EF0BB43B-EF34-4192-8804-D5C0FA4A6A97", "1493BA78-4807-418C-A8CA-BAB2FE9EB28A", "4D1E55B2-F16F-11CF-88CB-001111000030" };
            foreach (var gs in guids)
            {
                var g = new Guid(gs);
                foreach (var p in Interfaces(g))
                    if (p.IndexOf("06a3", StringComparison.OrdinalIgnoreCase) >= 0 || g != new Guid("4D1E55B2-F16F-11CF-88CB-001111000030"))
                        Console.WriteLine("{0}  {1}", gs, p);
            }
            return;
        }
        if (cmd == "hid")
        {
            HidDump(args.Length > 1 ? int.Parse(args[1]) : 3, args.Length > 2 ? int.Parse(args[2]) : 0);
            return;
        }
        var path = Interfaces(Toronto)[0];
        using (var h = Open(path))
        {
            switch (cmd)
            {
                case "info":
                    foreach (var kv in new Dictionary<string, uint> { { "Version", 0xA08 }, { "IsProfileActive", 0xA0A }, { "Alias", 0xA06 }, { "Balias", 0xA07 }, { "ShiftState", 0xA12 } })
                    {
                        try
                        {
                            var o = Ioctl(h, Ctl(kv.Value), null, kv.Key == "IsProfileActive" ? 4 : 16);
                            string extra = o.Length == 16 ? "  guid=" + new Guid(o) : "";
                            Console.WriteLine("{0,-16} {1}{2}", kv.Key, Hex(o), extra);
                        }
                        catch (Exception ex) { Console.WriteLine("{0,-16} ERR {1}", kv.Key, ex.Message); }
                    }
                    break;
                case "getprofile":
                    {
                        var active = Ioctl(h, Ctl(0xA0A), null, 4);
                        var inp = new byte[] { 0, 0, 0, 1, active[0], active[1], active[2], active[3] };
                        var o = Ioctl(h, Ctl(0xA01), inp, 1024);
                        Console.WriteLine("raw[0..16]: " + Hex(o.Length > 16 ? new ArraySegment<byte>(o, 0, 16).ToArray() : o));
                        if (o.Length > 6) Console.WriteLine(Encoding.Unicode.GetString(o, 6, o.Length - 6));
                        break;
                    }
                case "mfd":
                    {
                        // mfd <line 1-3> <text>
                        int line = int.Parse(args[1]);
                        string text = args.Length > 2 ? args[2] : "";
                        ushort lineCmd = (ushort)(line == 1 ? 0xD1 : line == 2 ? 0xD2 : 0xD4);
                        VendorOut(h, 0x91, 0, (ushort)(lineCmd | 0x08)); // clear
                        for (int i = 0; i < text.Length && i < 16; i += 2)
                        {
                            byte c1 = (byte)text[i];
                            byte c2 = i + 1 < text.Length ? (byte)text[i + 1] : (byte)' ';
                            VendorOut(h, 0x91, (ushort)(c1 | (c2 << 8)), lineCmd);
                        }
                        Console.WriteLine("ok");
                        break;
                    }
                case "setprofile":
                    {
                        // setprofile <file> [bom]
                        string text = Path.GetFullPath(args[1]);
                        if (args.Length > 2 && args[2] == "bom") text = "ï»¿" + text;
                        var str = Encoding.Unicode.GetBytes(text);
                        var inp = new byte[12 + str.Length];
                        inp[3] = 1; inp[4] = inp[5] = inp[6] = inp[7] = 0xFF;
                        Array.Copy(str, 0, inp, 10, str.Length);
                        byte[] id;
                        try { id = Ioctl(h, Ctl(0xA00), inp, 4); }
                        catch (Exception ex) { Console.WriteLine("SetProfile failed: " + ex.Message); return; }
                        Console.WriteLine("SetProfile -> " + Hex(id));
                        var act = new byte[] { 0, 0, 0, 1, id[0], id[1], id[2], id[3] };
                        try { Console.WriteLine("Activate -> " + Hex(Ioctl(h, Ctl(0xA03), act, 4))); }
                        catch (Exception ex) { Console.WriteLine("Activate failed: " + ex.Message); }
                        break;
                    }
                case "clear":
                    Ioctl(h, Ctl(0xA02), new byte[] { 0, 0, 0, 1, 0xFF, 0xFF, 0xFF, 0xFF }, 0);
                    Console.WriteLine("cleared");
                    break;
                case "cpltest":
                    {
                        Console.WriteLine("StartCplMode: " + Hex(Ioctl(h, Ctl(0xA0B), null, 0)));
                        HidDump(2, 0);
                        Console.WriteLine("StopCplMode: " + Hex(Ioctl(h, Ctl(0xA0C), null, 0)));
                        HidDump(2, 0);
                        Console.WriteLine("StartCplMode again, then exit without stopping");
                        Ioctl(h, Ctl(0xA0B), null, 0);
                        break;
                    }
                case "cploff":
                    Console.WriteLine("StopCplMode: " + Hex(Ioctl(h, Ctl(0xA0C), null, 0)));
                    break;
                case "vin":
                    {
                        // vin <req> <value> <index> <len>  (hex)
                        byte req = Convert.ToByte(args[1], 16);
                        ushort value = Convert.ToUInt16(args[2], 16), index = Convert.ToUInt16(args[3], 16);
                        var buf = new byte[] { req, (byte)value, (byte)(value >> 8), (byte)index, (byte)(index >> 8) };
                        Console.WriteLine(Hex(Ioctl(h, Ctl(0xAF2), buf, Convert.ToInt32(args[4], 16))));
                        break;
                    }
                case "vout":
                    VendorOut(h, Convert.ToByte(args[1], 16), Convert.ToUInt16(args[2], 16), Convert.ToUInt16(args[3], 16));
                    Console.WriteLine("ok");
                    break;
                default:
                    Console.WriteLine("unknown command");
                    break;
            }
        }
    }
}

static class Ext
{
    public static T[] ToArray<T>(this ArraySegment<T> s) { var a = new T[s.Count]; Array.Copy(s.Array, s.Offset, a, 0, s.Count); return a; }
}


