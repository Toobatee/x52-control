using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace X52Control
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--make-icon") { WriteIcon(args[1]); return; }
            bool created;
            using (var mutex = new Mutex(true, "X52Control.SingleInstance", out created))
            {
                if (!created)
                {
                    PostMessage((IntPtr)0xFFFF, MainForm.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Theme.Init();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var core = new AppCore())
                {
                    core.Start();
                    if (args.Contains("--demo"))
                    {
                        // sample curves for layout screenshots: in memory only, never saved or sent to the driver
                        core.Settings.LiveApply = false;
                        core.Current.Curves[Profile.Key("M1", 0x30)] = new CurveSettings { Centered = true, DeadCenter = 0.04, Curvature = 0.55 };
                        core.Current.Curves[Profile.Key("M2", 0x32)] = new CurveSettings
                        {
                            UseCustom = true,
                            Custom = new System.Collections.Generic.List<CurvePoint> { new CurvePoint(0, 0), new CurvePoint(0.3, 0.1), new CurvePoint(0.7, 0.75), new CurvePoint(1, 1) }
                        };
                        var demo = new InputState { Sequence = 1, Hat = 2 };
                        foreach (var v in new[] { new[] { 1, 0x30, 1320, 2047 }, new[] { 1, 0x31, 790, 2047 }, new[] { 1, 0x35, 600, 1023 }, new[] { 1, 0x32, 178, 255 },
                            new[] { 1, 0x33, 128, 255 }, new[] { 1, 0x34, 215, 255 }, new[] { 1, 0x36, 40, 255 }, new[] { 5, 0x24, 11, 15 }, new[] { 5, 0x26, 6, 15 } })
                        {
                            demo.Values[InputState.Key(v[0], v[1])] = v[2];
                            demo.Max[InputState.Key(v[0], v[1])] = v[3];
                        }
                        demo.Buttons.Add(1);
                        demo.Buttons.Add(4);
                        core.DemoInput = demo;
                        if (X52Driver.FindPath() == null) core.ShowDemoDevice();
                    }
                    var form = new MainForm(core, args.Contains("--tray"));
                    // --shots <dir>: render every page to PNG (used for testing the layout) and exit
                    int shots = Array.IndexOf(args, "--shots");
                    if (shots >= 0 && shots + 1 < args.Length) { Screenshots(form, args[shots + 1]); return; }
                    Application.Run(form);
                }
            }
        }

        static void Screenshots(MainForm form, string dir)
        {
            Directory.CreateDirectory(dir);
            form.Show();
            for (int i = 0; i < form.PageCount; i++)
            {
                form.SelectPage(i);
                Capture(form, Path.Combine(dir, "page" + i + ".png"), i == 0 ? 2500 : 700);
            }
            form.SelectPage(1);
            form.Curves.Show(3, 2, false); // throttle, mode 2 (custom points in --demo)
            Capture(form, Path.Combine(dir, "curves_m2_throttle.png"), 500);
            form.Curves.Show(1, 3, true);  // stick Y, mode 3 + pinkie (inherited)
            Capture(form, Path.Combine(dir, "curves_m3p_y.png"), 500);
            form.Quit();
        }

        // Multi-resolution .ico (PNG-compressed entries) for the build to embed.
        static void WriteIcon(string path)
        {
            var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
            var images = sizes.Select(s =>
            {
                using (var bmp = new Bitmap(s, s))
                using (var ms = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        Sidebar.DrawLogo(g, new RectangleF(0, 0, s - 0.5f, s - 0.5f));
                    }
                    bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    return ms.ToArray();
                }
            }).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var img in images) w.Write(img);
            }
        }

        static void Capture(Form form, string file, int settleMs)
        {
            var until = DateTime.Now.AddMilliseconds(settleMs);
            while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(15); }
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                bmp.Save(file);
            }
        }
    }
}
