using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace TaskbarStrip
{
    // One device: icon, percentage and a charging bolt.
    class Cell : Border
    {
        static readonly DependencyProperty LevelProperty = DependencyProperty.Register("Level", typeof(double), typeof(Cell),
            new PropertyMetadata(0.0, (d, e) => ((Cell)d).text.Text = Math.Round((double)e.NewValue) + "%"));

        readonly Path icon = new Path
        {
            StrokeThickness = 1.3, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        };
        readonly TextBlock text = new TextBlock
        {
            Text = "0%", FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 12, MinWidth = 28,
            Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        };
        readonly Path bolt = new Path
        {
            Data = Geometry.Parse(Strip.Bolt), Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        };
        readonly SolidColorBrush hover = new SolidColorBrush(Colors.Transparent);
        bool light, charging;

        public Cell()
        {
            Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(icon);
            row.Children.Add(text);
            row.Children.Add(bolt);
            Child = row;
            Padding = new Thickness(7, 6, 7, 6);
            CornerRadius = new CornerRadius(4);
            Background = hover;
            ToolTipService.SetInitialShowDelay(this, 100); // WPF waits a full second otherwise
            MouseEnter += (s, e) => Highlight(true);
            MouseLeave += (s, e) => Highlight(false);
        }

        public void Show(Item item, bool lightTaskbar, bool animate)
        {
            light = lightTaskbar;
            Brush brush = new SolidColorBrush(item.Low
                ? (light ? Color.FromRgb(0xB4, 0x23, 0x18) : Color.FromRgb(0xFF, 0x8A, 0x80))
                : (light ? Color.FromRgb(0x1A, 0x1A, 0x1A) : Colors.White));
            icon.Data = Geometry.Parse(Strip.Icons[item.Kind]);
            icon.Stroke = text.Foreground = bolt.Fill = brush;
            ToolTip = item.Title;
            Animate(this, LevelProperty, item.Percent, 500, animate);

            bolt.Visibility = item.Charging ? Visibility.Visible : Visibility.Collapsed;
            if (item.Charging == charging) return;
            charging = item.Charging;
            var pulse = new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
            bolt.BeginAnimation(OpacityProperty, charging && SystemParameters.ClientAreaAnimation ? pulse : null);
        }

        void Highlight(bool on)
        {
            Color ink = light ? Colors.Black : Colors.White;
            var fade = new ColorAnimation(Color.FromArgb((byte)(on ? 0x1C : 0), ink.R, ink.G, ink.B), TimeSpan.FromMilliseconds(on ? 100 : 180));
            hover.BeginAnimation(SolidColorBrush.ColorProperty, fade);
        }

        // Eases from the current value; with animation off the value is set at once.
        public static void Animate(DependencyObject target, DependencyProperty property, double to, int milliseconds, bool animate)
        {
            if (!animate)
            {
                ((IAnimatable)target).BeginAnimation(property, null);
                target.SetValue(property, to);
                return;
            }
            var move = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            ((IAnimatable)target).BeginAnimation(property, move);
        }
    }
}
