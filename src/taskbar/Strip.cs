using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.Windows.Shapes.Path;
using Files = System.IO.Path;

// Draws Battery Hub's levels beside the tray. It is a window of its own laid over the taskbar; it only
// reads where the tray is. Battery Hub starts it and feeds it (src/main/taskbar.js).
namespace TaskbarStrip
{
    class Strip : Window
    {
        // Outlines on a 16x16 grid.
        internal static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            { "headset", "M2,11 V8 A6,6 0 0 1 14,8 V11 M2,9.5 H5 V14 H3.5 A1.5,1.5 0 0 1 2,12.5 Z M14,9.5 H11 V14 H12.5 A1.5,1.5 0 0 0 14,12.5 Z" },
            { "mouse", "M8,1.5 A4.5,4.5 0 0 1 12.5,6 V10 A4.5,4.5 0 0 1 3.5,10 V6 A4.5,4.5 0 0 1 8,1.5 Z M8,1.5 V6" },
            { "keyboard", "M1.5,4 H14.5 V12 H1.5 Z M4,6.5 H5 M7.5,6.5 H8.5 M11,6.5 H12 M5,9.5 H11" },
            { "controller", "M5,4.5 H11 A3.5,3.5 0 0 1 11,11.5 H5 A3.5,3.5 0 0 1 5,4.5 Z M4,8 H7 M5.5,6.5 V9.5 M10.5,8 H11.5" },
            { "battery", "M1.5,5 H13 V11 H1.5 Z M14.5,7 V9" }
        };
        internal const string Bolt = "M5,0 L1,7 H4 L3,12 L7,5 H4 Z";

        readonly StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
        readonly Dictionary<string, Cell> cells = new Dictionary<string, Cell>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = Tick };
        List<Item> items = new List<Item>();
        TextWriter replies;
        MenuItem openItem, quitItem;
        int? trayEdge;
        bool visible, closing, light;
        readonly TranslateTransform slide = new TranslateTransform { Y = SlideDistance };
        WinEventProc onForeground;

        Strip()
        {
            Title = "Battery Hub taskbar levels";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.Width;
            Height = SlideDistance;
            Left = Top = -10000; // placed by the first update
            panel.VerticalAlignment = VerticalAlignment.Center;
            Content = new Grid { Children = { panel } };
            MouseLeftButtonUp += (s, e) => Reply("open");
            ContextMenu = BuildMenu();
            panel.Opacity = 0; // slides in once it has a place
            panel.RenderTransform = slide;
            SourceInitialized += (s, e) =>
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                SetWindowLong(handle, GWL_EXSTYLE, GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                Attach(handle);
                // React to a window switch at once, without waiting for the next tick.
                onForeground = (hook, evt, window, obj, child, thread, time) => Refresh();
                SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, onForeground, 0, 0, 0);
            };
            timer.Tick += (s, e) => Refresh();
            timer.Start();
        }

        void Refresh()
        {
            if (closing) return;
            bool nowLight = TaskbarIsLight();
            if (nowLight != light)
            {
                light = nowLight;
                Draw(items, light, false);
            }
            PlaceOnTaskbar();
        }

        // An owned window is always above its owner. Without this, the taskbar covers the readout
        // while Start or Search is open. Explorer restarting closes it, and Battery Hub starts a new one.
        static void Attach(IntPtr handle)
        {
            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar != IntPtr.Zero) SetWindowLongPtr(handle, GWLP_HWNDPARENT, taskbar);
        }

        // One line from Battery Hub: the devices to show and the menu's words.
        void Receive(string line)
        {
            var message = new JavaScriptSerializer().Deserialize<Message>(line);
            if (message == null || message.items == null || closing) return;
            openItem.Header = message.open;
            quitItem.Header = message.quit;
            items = message.items;
            Draw(items, light, SystemParameters.ClientAreaAnimation);
            Refresh();
        }

        class Message
        {
            public List<Item> items { get; set; }
            public string open { get; set; }
            public string quit { get; set; }
        }

        void Reply(string word)
        {
            if (replies != null) replies.WriteLine(word);
        }

        // Stdin closing means Battery Hub turned the readout off, quit or crashed.
        void Listen()
        {
            var reader = new Thread(() =>
            {
                var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
                for (string line = input.ReadLine(); line != null; line = input.ReadLine())
                {
                    string copy = line;
                    Dispatcher.BeginInvoke(new Action(() => Receive(copy)));
                }
                Dispatcher.BeginInvoke(new Action(Exit));
            });
            reader.IsBackground = true;
            reader.Start();
        }

        // Updates the cells in place, so only what changed moves.
        void Draw(List<Item> list, bool light, bool animate)
        {
            foreach (string id in cells.Keys.Except(list.Select(i => i.Id)).ToList())
            {
                Cell gone = cells[id];
                cells.Remove(id);
                gone.Leave(animate, () => panel.Children.Remove(gone));
            }
            for (int index = 0; index < list.Count; index++)
            {
                Item item = list[index];
                Cell cell;
                bool added = !cells.TryGetValue(item.Id, out cell);
                if (added) cells[item.Id] = cell = new Cell();
                cell.Show(item, light, animate && !added);
                if (panel.Children.IndexOf(cell) != index)
                {
                    panel.Children.Remove(cell);
                    panel.Children.Insert(Math.Min(index, panel.Children.Count), cell);
                }
                if (added && animate) cell.Enter();
            }
        }

        // The readout is its own window laid over the taskbar. It only reads where the tray is.
        void PlaceOnTaskbar()
        {
            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            Box bar, notify, own, front;
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (taskbar == IntPtr.Zero || tray == IntPtr.Zero || !GetWindowRect(taskbar, out bar) || !GetWindowRect(tray, out notify) || !GetWindowRect(handle, out own))
            {
                SetVisible(false); // Explorer is restarting
                return;
            }
            var bounds = System.Windows.Forms.Screen.FromHandle(taskbar).Bounds;
            var screen = new Box(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            IntPtr foreground = GetForegroundWindow();
            bool fullscreen = foreground != IntPtr.Zero && foreground != GetShellWindow() && ClassOf(foreground) != "WorkerW"
                && GetWindowRect(foreground, out front) && Core.IsFullscreen(front, screen, IsMaximised(foreground));
            bool show = items.Count > 0 && !fullscreen && Core.TaskbarRaised(bar, screen);

            // The window is as tall as the taskbar, so the contents can slide off the screen edge.
            int barHeight = bar.Bottom - bar.Top;
            var target = PresentationSource.FromVisual(this);
            if (target != null)
            {
                double height = barHeight / target.CompositionTarget.TransformToDevice.M22;
                if (Math.Abs(Height - height) > 0.5) Height = height;
            }

            // The right edge glides when the tray changes width.
            int edge = trayEdge.HasValue && SystemParameters.ClientAreaAnimation ? Core.Glide(trayEdge.Value, notify.Left) : notify.Left;
            trayEdge = edge;
            Box at = Core.Place(screen, barHeight, edge, own.Right - own.Left, 4);
            if (at.Left != own.Left || at.Top != own.Top) SetWindowPos(handle, IntPtr.Zero, at.Left, at.Top, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOZORDER);
            // Only raise it when the taskbar has got above it, so it doesn't fight menus and tooltips.
            if (show && !IsAbove(handle, taskbar)) SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            SetVisible(show);
        }

        // Slides with the timing of the taskbar's own animation. The render thread draws it, so it is
        // smooth whatever the timer is doing.
        void SetVisible(bool show)
        {
            if (show == visible) return;
            visible = show;
            if (!SystemParameters.ClientAreaAnimation)
            {
                Cell.Animate(panel, OpacityProperty, show ? 1 : 0, 0, false);
                Cell.Animate(slide, TranslateTransform.YProperty, show ? 0 : SlideDistance, 0, false);
                return;
            }
            var time = TimeSpan.FromMilliseconds(show ? 250 : 380);
            var move = new DoubleAnimation(show ? 0 : Height, time) { EasingFunction = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseInOut } };
            var fade = new DoubleAnimation(show ? 1 : 0, time) { EasingFunction = new QuadraticEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn } };
            slide.BeginAnimation(TranslateTransform.YProperty, move);
            panel.BeginAnimation(OpacityProperty, fade);
        }

        static bool IsAbove(IntPtr window, IntPtr other)
        {
            for (IntPtr below = GetWindow(window, GW_HWNDNEXT); below != IntPtr.Zero; below = GetWindow(below, GW_HWNDNEXT))
                if (below == other) return true;
            return false;
        }

        static bool TaskbarIsLight()
        {
            object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
            return value is int && (int)value == 1;
        }

        ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            openItem = new MenuItem { Header = "Open Battery Hub" };
            openItem.Click += (s, e) => Reply("open");
            quitItem = new MenuItem { Header = "Quit Battery Hub" };
            quitItem.Click += (s, e) => Reply("quit");
            menu.Items.Add(openItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(quitItem);
            return menu;
        }

        // Slides out before closing.
        void Exit()
        {
            closing = true;
            timer.Stop();
            SetVisible(false);
            var close = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            close.Tick += (s, e) => Application.Current.Shutdown();
            close.Start();
        }

        static void Log(Exception error)
        {
            try { File.WriteAllText(Files.Combine(Files.GetTempPath(), "battery-hub-taskbar.log"), DateTime.Now + " " + error); }
            catch (IOException) { }
        }

        [STAThread]
        static void Main()
        {
            SetProcessDPIAware();
            var strip = new Strip { light = TaskbarIsLight() };
            strip.replies = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            var app = new Application();
            // Log and carry on: a readout that vanishes is worse than one missed update.
            app.DispatcherUnhandledException += (s, e) =>
            {
                Log(e.Exception);
                e.Handled = true;
            };
            strip.Listen();
            app.Run(strip);
        }

        const int GWL_STYLE = -16, WS_CAPTION = 0xC00000;
        const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
        const uint GW_HWNDNEXT = 2, EVENT_SYSTEM_FOREGROUND = 3;
        const double SlideDistance = 48; // the taskbar height before the real one is read
        const int GWLP_HWNDPARENT = -8;
        static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(15);
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        // A fullscreen app drops its title bar; a maximised window keeps it.
        static bool IsMaximised(IntPtr window)
        {
            return IsZoomed(window) && (GetWindowLong(window, GWL_STYLE) & WS_CAPTION) == WS_CAPTION;
        }

        static string ClassOf(IntPtr window)
        {
            var name = new System.Text.StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            return name.ToString();
        }

        delegate void WinEventProc(IntPtr hook, uint evt, IntPtr window, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
    }
}
