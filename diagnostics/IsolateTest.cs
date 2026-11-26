using System;
using System.Diagnostics;
using System.Threading;
using X52Control;

// Finds which kind of USB command makes the stick re-centre. One continuous hold (stick fully right),
// stepping from the gentlest traffic to the most aggressive; stops at the first re-centre jump.
// Usage: IsolateTest.exe [firstStep]
static class IsolateTest
{
    class Step
    {
        public string Name; public double Seconds; public int IntervalMs; public Action<X52Driver, int> Send;
        public Step(string n, double s, int ms, Action<X52Driver, int> a) { Name = n; Seconds = s; IntervalMs = ms; Send = a; }
    }

    static void Main(string[] args)
    {
        int first = args.Length > 0 ? int.Parse(args[0]) : 1;
        double seconds = args.Length > 1 ? double.Parse(args[1]) : 0; // overrides each step's duration
        var steps = new[]
        {
            new Step("idle (nothing sent)", 3, 0, null),
            new Step("clock time, every 300 ms", 4, 300, (d, i) => { var n = DateTime.Now; d.SetClock1(n.Hour, n.Minute, true); }),
            new Step("clock 2+3 offsets, every 300 ms", 4, 300, (d, i) => { d.SetClockOffset(2, 0, true); d.SetClockOffset(3, -480, true); }),
            new Step("date, every 300 ms", 4, 300, (d, i) => { var n = DateTime.Now; d.SetDate(n.Day, n.Month, n.Year % 100); }),
            new Step("SHIFT indicator, every 300 ms", 4, 300, (d, i) => d.SetShiftIndicator(i % 2 == 0)),
            new Step("brightness, every 300 ms", 4, 300, (d, i) => { d.SetMfdBrightness(100); d.SetLedBrightness(100); }),
            new Step("one MFD line, 5x a second", 6, 200, (d, i) => d.SetLine(2, "THR " + (i % 100) + "%")),
            new Step("three MFD lines, 5x a second", 6, 200, (d, i) => { d.SetLine(0, "Default"); d.SetLine(1, "MODE " + (i % 3 + 1)); d.SetLine(2, "THR " + (i % 100) + "%"); }),
            new Step("three MFD lines, back to back", 4, 0, (d, i) => { d.SetLine(0, "STRESS " + i); d.SetLine(1, "STRESS " + i); d.SetLine(2, "STRESS " + i); }),
        };

        Console.WriteLine("USB command pacing: {0} ms between commands", X52Driver.MinGapMs);
        Console.WriteLine("If the stick is off-centre, unplug and replug the X52 now with your hands off it.");
        Console.WriteLine("Then push the stick FULLY RIGHT and hold it there, as still as you can, until the test says RELEASE.");
        Console.Write("Get into position, then press Enter... ");
        Console.ReadLine();
        using (var drv = X52Driver.TryOpen())
        using (var hid = new HidInput())
        {
            if (drv == null || !hid.Start()) { Console.WriteLine("X52 not found"); return; }
            Thread.Sleep(1500);
            int settled = -1;
            long seq = -1;
            string tripped = null;
            int failures = 0;
            for (int k = first - 1; k < steps.Length && tripped == null; k++)
            {
                var st = steps[k];
                Console.WriteLine("  step {0}: {1}", k + 1, st.Name);
                var sw = Stopwatch.StartNew();
                long nextSend = 0;
                int n = 0;
                double duration = seconds > 0 ? seconds : st.Seconds;
                while (sw.Elapsed.TotalSeconds < duration && tripped == null)
                {
                    if (st.Send != null && sw.ElapsedMilliseconds >= nextSend)
                    {
                        try { st.Send(drv, n++); }
                        catch (Exception) { failures++; }
                        nextSend = sw.ElapsedMilliseconds + st.IntervalMs;
                    }
                    else Thread.Sleep(1);
                    var s = hid.Latest;
                    if (s == null || s.Sequence == seq) continue;
                    seq = s.Sequence;
                    int x;
                    if (!s.Values.TryGetValue(InputState.Key(1, 0x30), out x)) continue;
                    if (settled < 0) { settled = x; continue; }
                    if (Math.Abs(x - settled) > 300)
                        tripped = string.Format("step {0} ({1}): X jumped {2} -> {3} after {4:0.0}s, {5} sends into the step", k + 1, st.Name, settled, x, sw.Elapsed.TotalSeconds, n);
                    else if (Math.Abs(x - settled) < 100) settled = x;
                }
            }
            Console.WriteLine("RELEASE the stick.");
            if (failures > 0) Console.WriteLine("  ({0} commands were rejected by the device)", failures);
            string result = tripped == null ? "RESULT: no re-centre in any step" : "RESULT: re-centre during " + tripped;
            Console.WriteLine(result);
            System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "isolate-results.txt"),
                string.Format("{0:u} gap={1}ms from-step={2} seconds={3} rejected={4} {5}\r\n", DateTime.Now, X52Driver.MinGapMs, first, seconds, failures, result));
            try { drv.SetLine(0, ""); drv.SetLine(1, ""); drv.SetLine(2, ""); } catch (Exception) { }
            Console.WriteLine("DONE - press Enter to close this window.");
            Console.ReadLine();
        }
    }
}
