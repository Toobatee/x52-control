using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using X52Control;

// Logs every throttle-wheel click (button 33 = up/away, 34 = down/towards you) while you scroll one direction,
// to see whether the hardware sends stray clicks the other way.
static class WheelTest
{
    class Click { public double Ms; public int Dir; }

    static void Main()
    {
        using (var hid = new HidInput())
        {
            if (!hid.Start()) { Console.WriteLine("X52 not found"); return; }
            Run(hid, "DOWN (towards you)", -1);
            Run(hid, "UP (away from you)", +1);
            Console.WriteLine("DONE");
        }
    }

    static void Run(HidInput hid, string label, int expected)
    {
        Console.WriteLine();
        Console.Write("Press Enter, then scroll the throttle wheel " + label + " only, one click at a time, for 10 seconds... ");
        Console.ReadLine();
        var clicks = new List<Click>();
        int up = hid.Presses(33), down = hid.Presses(34);
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 10)
        {
            int u = hid.Presses(33), d = hid.Presses(34);
            for (; up < u; up++) clicks.Add(new Click { Ms = sw.Elapsed.TotalMilliseconds, Dir = +1 });
            for (; down < d; down++) clicks.Add(new Click { Ms = sw.Elapsed.TotalMilliseconds, Dir = -1 });
            Thread.Sleep(1);
        }
        int good = clicks.Count(c => c.Dir == expected), bad = clicks.Count - good;
        Console.WriteLine("  {0} clicks: {1} correct, {2} backwards", clicks.Count, good, bad);
        // how soon after a correct click does a backwards one arrive?
        var gaps = new List<double>();
        for (int i = 0; i < clicks.Count; i++)
        {
            if (clicks[i].Dir == expected) continue;
            var prev = clicks.Take(i).Where(c => c.Dir == expected).LastOrDefault();
            var next = clicks.Skip(i + 1).Where(c => c.Dir == expected).FirstOrDefault();
            double gp = prev != null ? clicks[i].Ms - prev.Ms : double.NaN, gn = next != null ? next.Ms - clicks[i].Ms : double.NaN;
            gaps.Add(Math.Min(double.IsNaN(gp) ? 1e9 : gp, double.IsNaN(gn) ? 1e9 : gn));
            Console.WriteLine("    backwards click at {0,7:0} ms: {1,6:0} ms after previous correct click, {2,6:0} ms before next", clicks[i].Ms, gp, gn);
        }
        Console.Write("  sequence: ");
        Console.WriteLine(string.Join("", clicks.Select(c => c.Dir == expected ? "." : "X")));
    }
}
