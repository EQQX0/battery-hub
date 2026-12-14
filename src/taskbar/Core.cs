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
        // Left of the tray, at the taskbar's own height on screen, so it moves exactly when that does.
        public static Box Place(Box taskbar, int trayLeft, int width, int gap)
        {
            int left = trayLeft - gap - width;
            return new Box(left, taskbar.Top, left + width, taskbar.Bottom);
        }
    }
}
