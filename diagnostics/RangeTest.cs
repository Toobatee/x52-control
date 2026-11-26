using System;
using System.Collections.Generic;
using System.Threading;
using X52Control;

// Records the lowest and highest value each axis reaches while you sweep the controls.
static class RangeTest
{
    class Axis { public string Name; public int Page, Usage; public int Min = int.MaxValue, Max = int.MinValue, Logical = -1; }

    static void Main(string[] args)
    {
        int seconds = args.Length > 0 ? int.Parse(args[0]) : 40;
        var axes = new List<Axis>();
        foreach (var a in X52Layout.Axes) axes.Add(new Axis { Name = a.Name, Page = 1, Usage = a.Usage });
        axes.Add(new Axis { Name = "Ministick X", Page = 5, Usage = 0x24 });
        axes.Add(new Axis { Name = "Ministick Y", Page = 5, Usage = 0x26 });

        using (var hid = new HidInput())
        {
            if (!hid.Start()) { Console.WriteLine("X52 not found"); return; }
            Console.WriteLine("Sweep every axis to BOTH ends, slowly, a few times:");
            Console.WriteLine("  stick in full circles (pushing into the corners), twist both ways,");
            Console.WriteLine("  throttle fully back and fully forward, both rotaries both ways,");
            Console.WriteLine("  precision slider both ends, ministick in circles.");
            Console.WriteLine();
            Console.Write("Press Enter to start the " + seconds + " second test... ");
            Console.ReadLine();
            Console.WriteLine("GO - sweep everything now.");
            var end = DateTime.Now.AddSeconds(seconds);
            int lastShown = -1;
            long seq = -1;
            while (DateTime.Now < end)
            {
                var s = hid.Latest;
                if (s != null && s.Sequence != seq)
                {
                    seq = s.Sequence;
                    foreach (var a in axes)
                    {
                        int v, m;
                        ushort k = InputState.Key(a.Page, a.Usage);
                        if (!s.Values.TryGetValue(k, out v) || !s.Max.TryGetValue(k, out m)) continue;
                        a.Logical = m;
                        a.Min = Math.Min(a.Min, v);
                        a.Max = Math.Max(a.Max, v);
                    }
                }
                int left = (int)Math.Ceiling((end - DateTime.Now).TotalSeconds);
                if (left != lastShown && left % 5 == 0) { Console.WriteLine("  {0}s left...", left); lastShown = left; }
                Thread.Sleep(5);
            }
        }

        Console.WriteLine();
        Console.WriteLine("RESULTS (raw values reported by the stick)");
        Console.WriteLine("{0,-18} {1,8} {2,8} {3,8} {4,9} {5,9}", "axis", "range", "min", "max", "low gap", "high gap");
        foreach (var a in axes)
        {
            if (a.Logical < 0) { Console.WriteLine("{0,-18} not reported", a.Name); continue; }
            double lo = 100.0 * a.Min / a.Logical, hi = 100.0 * (a.Logical - a.Max) / a.Logical;
            Console.WriteLine("{0,-18} {1,8} {2,8} {3,8} {4,8:0.0}% {5,8:0.0}%", a.Name, "0-" + a.Logical, a.Min, a.Max, lo, hi);
        }
        Console.WriteLine("DONE");
    }
}
