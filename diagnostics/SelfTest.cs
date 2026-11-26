using System;
using System.Threading;
using X52Control;

// Console harness for the core library: generates a profile, applies it, reads the axes back.
static class SelfTest
{
    static void Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "status";
        using (var drv = X52Driver.TryOpen())
        {
            if (drv == null) { Console.WriteLine("X52 not found"); return; }
            Console.WriteLine("{0}  driver {1}", drv.Model, drv.DriverVersion);
            Console.WriteLine("shift: {0}", Describe(drv.CurrentShift()));
            Console.WriteLine("profile: {0}", drv.ActiveProfilePath());
            var p = new Profile { Name = "SelfTest" };
            if (cmd == "pr0")
            {
                p.Curves[Profile.Key("M1", 0x32)] = new CurveSettings { Curvature = 1 };
                p.Curves[Profile.Key("M2", 0x30)] = new CurveSettings { Centered = true, DeadCenter = 0.1, Curvature = 0.5 };
                Console.WriteLine(p.ToPr0());
                return;
            }
            if (cmd == "apply")
            {
                // Throttle: full cubic in mode 1 -> 214 should read back as ~118 (cubic of 0.839)
                p.Curves[Profile.Key("M1", 0x32)] = new CurveSettings { Curvature = 1 };
                string path = p.WriteDriverFile();
                drv.SetProfile(path);
                Console.WriteLine("applied {0}", path);
                Console.WriteLine("profile: {0}", drv.ActiveProfilePath());
            }
            if (cmd == "clear") { drv.ClearProfile(); Console.WriteLine("cleared"); }
            using (var hid = new HidInput())
            {
                if (!hid.Start()) { Console.WriteLine("HID open failed"); return; }
                for (int i = 0; i < 30 && hid.Latest == null; i++) Thread.Sleep(100);
                var s = hid.Latest;
                if (s == null) { Console.WriteLine("no reports"); return; }
                foreach (var ax in X52Layout.Axes)
                    Console.WriteLine("  {0,-18} {1:0.000}", ax.Name, s.Norm(1, ax.Usage));
                Console.WriteLine("  buttons: {0}  hat: {1}", string.Join(",", s.Buttons), s.Hat);
                var curve = p.Effective("M1", 0x32).BuildPoints();
                double outv = s.Norm(1, 0x32);
                Console.WriteLine("  throttle physical (inverted from curve): {0:0.000}", CurveSettings.Invert(curve, outv));
            }
            Console.WriteLine("shift: {0}", Describe(drv.CurrentShift()));
        }
    }

    static string Describe(Guid g)
    {
        var s = X52Layout.ShiftByGuid(g);
        return s != null ? s.Name : g.ToString();
    }
}
