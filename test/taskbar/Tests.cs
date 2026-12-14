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
        Box screen = new Box(0, 0, 1920, 1080);
        Box bar = new Box(0, 1032, 1920, 1080);
        Box at = Core.Place(bar, 1700, 140, 32, 8);
        Eq("right edge sits left of tray", 1692, at.Right);
        Eq("left edge", 1552, at.Left);
        Eq("centred on taskbar", 1040, at.Top);

        Eq("fullscreen window", true, Core.IsFullscreen(screen, screen, false));
        Eq("maximised over auto-hidden taskbar", false, Core.IsFullscreen(new Box(-8, -8, 1928, 1088), screen, true));
        Eq("smaller window", false, Core.IsFullscreen(new Box(0, 0, 800, 600), screen, false));
        Eq("auto-hidden taskbar", true, Core.TaskbarHidden(new Box(0, 1078, 1920, 1126), screen));
        Eq("sliding taskbar still shows", false, Core.TaskbarHidden(new Box(0, 1060, 1920, 1108), screen));
        Eq("shown taskbar", false, Core.TaskbarHidden(bar, screen));

        Eq("glide moves part of the way", 135, Core.Glide(100, 200));
        Eq("glide goes back too", 165, Core.Glide(200, 100));
        Eq("glide lands", 200, Core.Glide(199, 200));
        Eq("glide never stalls", 101, Core.Glide(100, 102));

        Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
