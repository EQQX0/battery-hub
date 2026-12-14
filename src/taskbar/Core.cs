using System;

namespace TaskbarStrip
{
    public class Item
    {
        public string Id;
        public string Kind;
        public string Title;
        public int Percent;
        public bool Charging;
        public bool Low;
    }

    public struct Box
    {
        public int Left, Top, Right, Bottom;
        public Box(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
    }

    // Placement maths, kept apart from the window so it can be tested.
    public static class Core
    {
        public static Box Place(Box taskbar, int trayLeft, int width, int height, int gap)
        {
            int left = trayLeft - gap - width;
            int top = taskbar.Top + (taskbar.Bottom - taskbar.Top - height) / 2;
            return new Box(left, top, left + width, top + height);
        }

        // With an auto-hidden taskbar a maximised window covers the screen too, and it is not fullscreen.
        public static bool IsFullscreen(Box window, Box screen, bool maximised)
        {
            return !maximised && window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;
        }

        // One animation step towards the target: fast at first, slower as it arrives.
        public static int Glide(int current, int target)
        {
            int left = target - current;
            if (Math.Abs(left) <= 1) return target;
            int step = (int)Math.Round(left * 0.35);
            return current + (step == 0 ? Math.Sign(left) : step);
        }

        // An auto-hidden taskbar keeps a sliver on screen.
        public static bool TaskbarHidden(Box taskbar, Box screen)
        {
            int visible = Math.Min(taskbar.Bottom, screen.Bottom) - Math.Max(taskbar.Top, screen.Top);
            return visible <= 4;
        }
    }
}
