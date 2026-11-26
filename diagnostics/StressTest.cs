using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using X52Control;

// Catches the stick re-centring itself. While the stick is held steadily deflected, a re-centre shows up as
// a sudden jump towards the middle with no hand movement. Three phases: baseline, heavy MFD/clock traffic
// (what X52 Control sends), and the user wiggling the stick-to-throttle cable.
static class StressTest
{
    static readonly int[] Usages = { 0x30, 0x31, 0x35 };
    static readonly string[] Names = { "X", "Y", "Twist" };
    static readonly int[] Max = { 2047, 2047, 1023 };

    static void Main()
    {
        using (var drv = X52Driver.TryOpen())
        using (var hid = new HidInput())
        {
            if (drv == null || !hid.Start()) { Console.WriteLine("X52 not found"); return; }
            Console.WriteLine("For every phase: push the stick FULLY RIGHT and hold it there as still as you can.");
            Console.WriteLine("If the stick re-centres itself the test will see its reading jump while your hand doesn't move.");
            string trigger = null;
            trigger = trigger ?? Phase(hid, drv, "1/3 baseline: just hold the stick right", false);
            trigger = trigger ?? Phase(hid, drv, "2/3 display stress: hold the stick right (the MFD will flicker)", true);
            trigger = trigger ?? Phase(hid, drv, "3/3 cable: hold the stick right AND wiggle the stick-to-throttle cable at both ends", false);

            Console.WriteLine();
            Console.Write("Now LET GO of the stick. Press Enter, then move only the throttle for 5 seconds... ");
            Console.ReadLine();
            var rest = Collect(hid, 5);
            Console.WriteLine("  centre after the test:");
            for (int i = 0; i < 3; i++)
            {
                if (rest[i].Count == 0) { Console.WriteLine("    {0,-6} no readings", Names[i]); continue; }
                rest[i].Sort();
                int med = rest[i][rest[i].Count / 2];
                Console.WriteLine("    {0,-6} rests at {1,5}  offset {2,6:+0.0;-0.0;0.0}%", Names[i], med, (med - Max[i] / 2.0) / (Max[i] / 2.0) * 100);
            }
            Console.WriteLine(trigger == null ? "RESULT: no re-centre detected in any phase" : "RESULT: re-centre detected during " + trigger);
            drv.SetLine(0, ""); drv.SetLine(1, ""); drv.SetLine(2, "");
            Console.WriteLine("DONE");
        }
    }

    // Returns the phase label if a re-centre jump was seen.
    static string Phase(HidInput hid, X52Driver drv, string label, bool stress)
    {
        Console.WriteLine();
        Console.Write("PHASE " + label + ". Get into position, then press Enter (20 seconds)... ");
        Console.ReadLine();
        Thread.Sleep(1500); // let the hand settle
        var sw = Stopwatch.StartNew();
        int[] settled = new int[3];
        bool haveSettled = false;
        long seq = -1, writes = 0;
        int frame = 0;
        string found = null;
        while (sw.Elapsed.TotalSeconds < 20)
        {
            if (stress)
            {
                // far more traffic than X52 Control ever sends: all three lines + clock + date + shift, back to back
                string t = (frame++ % 2 == 0) ? "STRESS TEST ####" : "stress test ----";
                try
                {
                    drv.SetLine(0, t); drv.SetLine(1, t); drv.SetLine(2, t);
                    var now = DateTime.Now;
                    drv.SetClock1(now.Hour, now.Minute, true);
                    drv.SetClockOffset(2, 0, true); drv.SetClockOffset(3, -480, true);
                    drv.SetDate(now.Day, now.Month, now.Year % 100);
                    drv.SetShiftIndicator(frame % 2 == 0);
                    writes += 3 * 9 + 6;
                }
                catch (Exception ex) { Console.WriteLine("  write failed: " + ex.Message); }
            }
            else Thread.Sleep(2);
            var s = hid.Latest;
            if (s == null || s.Sequence == seq) continue;
            seq = s.Sequence;
            var v = new int[3];
            bool ok = true;
            for (int i = 0; i < 3; i++) ok &= s.Values.TryGetValue(InputState.Key(1, Usages[i]), out v[i]);
            if (!ok) continue;
            if (!haveSettled) { settled = v; haveSettled = true; continue; }
            for (int i = 0; i < 3; i++)
            {
                int jump = Math.Abs(v[i] - settled[i]);
                if (jump > Max[i] * 0.15 && found == null)
                {
                    found = label.Substring(0, 3) + " (" + label.Substring(4).Split(':')[0] + ")";
                    Console.WriteLine();
                    Console.WriteLine("  !! {0} jumped {1} -> {2} at {3:0.0}s (hand held still?)", Names[i], settled[i], v[i], sw.Elapsed.TotalSeconds);
                }
            }
            // follow slow hand drift, but not sudden jumps
            for (int i = 0; i < 3; i++) if (Math.Abs(v[i] - settled[i]) < Max[i] * 0.05) settled[i] = v[i];
        }
        Console.WriteLine("  phase done{0}{1}", stress ? string.Format(" ({0} USB commands sent)", writes) : "", found == null ? ", no jump" : "");
        return found;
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
                for (int i = 0; i < 3; i++) { int v; if (s.Values.TryGetValue(InputState.Key(1, Usages[i]), out v)) res[i].Add(v); }
            }
            Thread.Sleep(2);
        }
        return res;
    }
}
