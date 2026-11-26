using System;
using System.Diagnostics;
using System.Threading;

namespace X52Control
{
    // Settings the mouse thread reads; replaced wholesale whenever the profile changes.
    public class MouseConfig
    {
        public bool Pointer, Wheel, InvertY, ReverseScroll, SmoothScroll;
        public double Speed = 700;       // px/s at full deflection
        public double Curve = 2;         // response exponent
        public int Deadzone;             // ministick steps
        public double ScrollPerClick = 1; // wheel notches per detent

        public static MouseConfig From(Profile p)
        {
            return new MouseConfig
            {
                Pointer = p.SmoothPointer,
                Wheel = p.SmoothWheel,
                InvertY = p.PointerInvertY,
                ReverseScroll = p.ReverseScroll,
                SmoothScroll = p.SmoothScroll,
                Speed = Math.Max(20, p.PointerSpeed),
                Curve = Math.Max(1, p.PointerCurve / 100.0),
                Deadzone = Math.Max(0, Math.Min(5, p.PointerDeadzone)),
                ScrollPerClick = Math.Max(0.05, p.ScrollAmount / 100.0),
            };
        }
    }

    // Turns the ministick and throttle wheel into smooth mouse input (instead of the driver's coarse version).
    // The ministick only has 16 positions, so speed is shaped by a curve and eased between steps.
    public sealed class MouseEngine : IDisposable
    {
        // Measured on the hardware: rolling the wheel away from you presses button 33, towards you button 34
        // (the reverse of the names in Logitech's stock profile).
        public const int WheelUpButton = 33, WheelDownButton = 34;
        public volatile MouseConfig Config;
        public Func<HidInput> Source;
        Thread thread;
        volatile bool stop;

        public void Start()
        {
            thread = new Thread(Loop) { IsBackground = true, Name = "X52 mouse", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        // Ministick value 0..15 -> signed speed fraction. Both middle values (7 and 8) count as centred.
        public static double Deflection(int v, int deadzone, double curve)
        {
            double off = v - 7.5;
            double a = Math.Abs(off) - 0.5 - deadzone;   // 0 at rest, up to 7 - deadzone at full travel
            double full = 7 - deadzone;
            if (a <= 0 || full <= 0) return 0;
            return Math.Sign(off) * Math.Pow(Math.Min(1, a / full), curve);
        }

        void Loop()
        {
            var clock = Stopwatch.StartNew();
            double last = 0, vx = 0, vy = 0, accX = 0, accY = 0, pendingWheel = 0, lastClickAt = -1;
            int lastUp = -1, lastDown = -1, lastClickDir = 0;
            HidInput lastHid = null;
            while (!stop)
            {
                Thread.Sleep(4);
                double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last);
                last = now;
                var c = Config;
                var hid = Source != null ? Source() : null;
                if (c == null || hid == null)
                {
                    vx = vy = accX = accY = pendingWheel = 0;
                    lastHid = null;
                    continue;
                }
                if (hid != lastHid) { lastHid = hid; lastUp = hid.Presses(WheelUpButton); lastDown = hid.Presses(WheelDownButton); }

                // pointer
                double tx = 0, ty = 0;
                var s = hid.Latest;
                if (c.Pointer && s != null)
                {
                    int x, y;
                    if (s.Values.TryGetValue(InputState.Key(5, 0x24), out x)) tx = Deflection(x, c.Deadzone, c.Curve) * c.Speed;
                    if (s.Values.TryGetValue(InputState.Key(5, 0x26), out y)) ty = Deflection(y, c.Deadzone, c.Curve) * c.Speed * (c.InvertY ? -1 : 1);
                }
                double k = 1 - Math.Exp(-dt / 0.06); // ease towards the target speed over ~60 ms
                vx += (tx - vx) * k;
                vy += (ty - vy) * k;
                if (tx == 0 && Math.Abs(vx) < 1) { vx = 0; accX = 0; }
                if (ty == 0 && Math.Abs(vy) < 1) { vy = 0; accY = 0; }
                accX += vx * dt;
                accY += vy * dt;
                int mx = (int)accX, my = (int)accY;
                if (mx != 0 || my != 0)
                {
                    accX -= mx;
                    accY -= my;
                    Native.MouseMove(mx, my);
                }

                int up = hid.Presses(WheelUpButton), down = hid.Presses(WheelDownButton);
                int nUp = up - lastUp, nDown = down - lastDown;
                lastUp = up;
                lastDown = down;
                if (!c.Wheel) { pendingWheel = 0; continue; }
                // A reverse click within 80 ms of the previous click can only be contact bounce: drop it.
                int clicks = 0;
                for (int i = 0; i < nUp + nDown; i++)
                {
                    int dir = i < nUp ? 1 : -1;
                    if (lastClickDir != 0 && dir != lastClickDir && now - lastClickAt < 0.08) continue;
                    clicks += dir;
                    lastClickDir = dir;
                    lastClickAt = now;
                }
                if (c.ReverseScroll) clicks = -clicks;
                pendingWheel += clicks * 120 * c.ScrollPerClick;
                int step;
                if (c.SmoothScroll)
                {
                    // spread each click over ~80 ms in small high-resolution steps
                    double want = pendingWheel * (1 - Math.Exp(-dt / 0.03));
                    step = (int)Math.Round(want);
                    if (Math.Abs(step) < 8) step = (int)(Math.Sign(pendingWheel) * Math.Min(8, Math.Abs(pendingWheel)));
                }
                else step = (int)pendingWheel;
                if (step != 0)
                {
                    pendingWheel -= step;
                    Native.MouseWheel(step);
                }
            }
        }

        public void Dispose()
        {
            stop = true;
            if (thread != null) thread.Join(500);
        }
    }
}
