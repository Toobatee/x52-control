using System;
using System.Runtime.InteropServices;
using System.Threading;
using X52Control;

// Checks that SendInput-based pointer moves land, and the ministick speed curve is sane.
static class MouseTest
{
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    static void Main()
    {
        Console.WriteLine("INPUT size: {0} (expect 40 on x64)", Marshal.SizeOf(typeof(Native.INPUT)));
        POINT a, b;
        GetCursorPos(out a);
        Native.MouseMove(40, 0);
        Thread.Sleep(50);
        GetCursorPos(out b);
        Native.MouseMove(-40, 0);
        Console.WriteLine("cursor moved by {0} px (pointer acceleration can change this)", b.X - a.X);
        Console.Write("deflection at curve 2.0:");
        for (int v = 0; v <= 15; v++) Console.Write(" {0}:{1:0.00}", v, MouseEngine.Deflection(v, 0, 2.0));
        Console.WriteLine();
    }
}
