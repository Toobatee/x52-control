using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using X52Control;

// Reads where X, Y and twist sit while the stick is untouched (the throttle is moved to make the
// device send reports), then where they settle after being deflected and released.
static class CenterTest
{
    static readonly int[] Usages = { 0x30, 0x31, 0x35 };
    static readonly string[] Names = { "Stick X", "Stick Y", "Twist" };

    static void Main()
    {
        using (var hid = new HidInput())
        {
            if (!hid.Start()) { Console.WriteLine("X52 not found"); return; }
            Console.WriteLine("STEP 1: let go of the stick completely (let it spring back to centre).");
            Console.Write("Press Enter, then move ONLY the throttle back and forth for 8 seconds... ");
            Console.ReadLine();
            Report("hands off", Collect(hid, 8));

            Console.WriteLine();
            Console.WriteLine("STEP 2: push the stick to a corner and twist it, let go; repeat in different directions.");
            Console.Write("Press Enter, do that for 10 seconds (keep nudging the throttle after each release)... ");
            Console.ReadLine();
            var all = Collect(hid, 10);
            Console.WriteLine("  full range seen in step 2:");
            for (int i = 0; i < 3; i++)
                if (all[i].Count > 0) Console.WriteLine("    {0,-8} min {1,5}  max {2,5}", Names[i], all[i].Min(), all[i].Max());
            Console.WriteLine("DONE");
        }
    }

    static List<int>[] Collect(HidInput hid, int seconds)
    {
        var res = new[] { new List<int>(), new List<int>(), new List<int>() };
        long seq = -1;
        var end = DateTime.Now.AddSeconds(seconds);
        while (DateTime.Now < end)
        {
            var s = hid.Latest;
            if (s != null && s.Sequence != seq)
            {
                seq = s.Sequence;
                for (int i = 0; i < 3; i++)
                {
                    int v;
                    if (s.Values.TryGetValue(InputState.Key(1, Usages[i]), out v)) res[i].Add(v);
                }
            }
            Thread.Sleep(2);
        }
        return res;
    }

    static void Report(string label, List<int>[] data)
    {
        int[] max = { 2047, 2047, 1023 };
        Console.WriteLine("  {0}: {1} readings", label, data[0].Count);
        for (int i = 0; i < 3; i++)
        {
            var d = data[i];
            if (d.Count == 0) { Console.WriteLine("    {0,-8} no readings (move the throttle during the test)", Names[i]); continue; }
            var sorted = d.OrderBy(v => v).ToList();
            int median = sorted[sorted.Count / 2];
            double centre = max[i] / 2.0;
            double offPct = (median - centre) / centre * 100;
            Console.WriteLine("    {0,-8} rests at {1,5} (ideal {2,6:0.0})  offset {3,6:+0.0;-0.0;0.0}%  jitter {4}..{5}",
                Names[i], median, centre, offPct, sorted[0], sorted[sorted.Count - 1]);
        }
    }
}
