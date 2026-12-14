using System;
using TaskbarStrip;

static class Tests
{
    static int failed;

    static void Eq(string name, object expected, object actual)
    {
        if (Equals(expected, actual)) return;
        failed++;
        Console.WriteLine("FAIL " + name + ": expected " + expected + ", got " + actual);
    }

    static int Main()
    {
        Box bar = new Box(0, 1032, 1920, 1080);
        Box at = Core.Place(bar, 1700, 140, 8);
        Eq("right edge sits left of tray", 1692, at.Right);
        Eq("left edge", 1552, at.Left);
        Eq("top is the taskbar's", 1032, at.Top);
        Eq("moves down with a leaving taskbar", 1060, Core.Place(new Box(0, 1060, 1920, 1108), 1700, 140, 8).Top);

        Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
