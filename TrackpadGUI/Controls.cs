using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace TrackpadGUI;

/// <summary>苹果风开关（iOS / macOS 样式）</summary>
public class GlassToggle : Grid
{
    private readonly Border _knob;
    private readonly SolidColorBrush _trackBrush;

    private static readonly Color OnColor = Color.FromRgb(0x30, 0xD1, 0x58);          // Apple 绿
    private static readonly Color OffColor = Color.FromArgb(0x38, 0x80, 0x80, 0x88);   // 半透明灰

    public event Action<bool>? Changed;
    public bool IsOn { get; private set; }

    public GlassToggle(bool on = false)
    {
        IsOn = on;
        Width = 46;
        Height = 26;
        Cursor = Cursors.Hand;

        _trackBrush = new SolidColorBrush(on ? OnColor : OffColor);
        var track = new Border
        {
            CornerRadius = new CornerRadius(13),
            Background = _trackBrush
        };

        _knob = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(on ? 22 : 2, 0, 0, 0),
            Effect = new DropShadowEffect
            {
                BlurRadius = 5,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.30,
                Color = Colors.Black
            }
        };

        Children.Add(track);
        Children.Add(_knob);

        MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Set(!IsOn, animate: true, raise: true);
        };
    }

    public void Set(bool on, bool animate = false, bool raise = false)
    {
        IsOn = on;
        double target = on ? 22 : 2;

        // 先清掉可能在跑的动画，否则直接赋值会被动画覆盖
        _knob.BeginAnimation(MarginProperty, null);
        _trackBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);

        if (animate)
        {
            var dur = new Duration(TimeSpan.FromMilliseconds(170));
            _knob.BeginAnimation(MarginProperty, new ThicknessAnimation(
                new Thickness(target, 0, 0, 0), dur)
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            _trackBrush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(on ? OnColor : OffColor, dur));
        }
        else
        {
            _knob.Margin = new Thickness(target, 0, 0, 0);
            _trackBrush.Color = on ? OnColor : OffColor;
        }

        if (raise) Changed?.Invoke(on);
    }
}

/// <summary>分段选择器（macOS Segmented Control）</summary>
public class Segmented : Grid
{
    private readonly List<(string Label, object Value, Border Box, TextBlock Text)> _items = new();
    private readonly Brush _selBg;
    private readonly Brush _selText;
    private readonly Brush _idleText;
    private int _selected = -1;

    public event Action<object>? Changed;

    public Segmented(Brush selBg, Brush selText, Brush idleText,
        params (string Label, object Value)[] items)
    {
        _selBg = selBg;
        _selText = selText;
        _idleText = idleText;

        foreach (var (label, value) in items)
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int i = 0; i < items.Length; i++)
        {
            var text = new TextBlock
            {
                Text = items[i].Label,
                FontSize = 12.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _idleText
            };
            var box = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(2),
                Background = Brushes.Transparent,
                Child = text,
                Cursor = Cursors.Hand
            };
            int index = i;
            box.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Select(index, raise: true);
            };

            _items.Add((items[i].Label, items[i].Value, box, text));
            Children.Add(box);
            Grid.SetColumn(box, i);
        }
    }

    public object? Value => _selected >= 0 ? _items[_selected].Value : null;

    public void Select(int index, bool raise = false)
    {
        if (index < 0 || index >= _items.Count) return;
        _selected = index;
        for (int i = 0; i < _items.Count; i++)
        {
            bool on = i == index;
            _items[i].Box.Background = on ? _selBg : Brushes.Transparent;
            _items[i].Text.Foreground = on ? _selText : _idleText;
            _items[i].Text.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }
        if (raise) Changed?.Invoke(_items[index].Value);
    }

    public void SelectValue(object value, bool raise = false)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (Equals(_items[i].Value, value)) { Select(i, raise); return; }
        }
        if (_items.Count > 0) Select(0, raise);
    }
}

/// <summary>苹果风滑块（整数刻度）</summary>
public class GlassSlider : Grid
{
    private readonly Border _fill;
    private readonly Ellipse _thumb;
    private readonly double _thumbDia = 18;

    public int Minimum { get; }
    public int Maximum { get; }
    public int Value { get; private set; }

    public event Action<int>? Changed;

    public GlassSlider(int min, int max, int value, Brush accent)
    {
        Minimum = min;
        Maximum = max;
        Value = Math.Clamp(value, min, max);
        Height = _thumbDia + 6;
        Cursor = Cursors.Hand;

        var track = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x80, 0x88))
        };

        _fill = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = accent
        };

        _thumb = new Ellipse
        {
            Width = _thumbDia,
            Height = _thumbDia,
            Fill = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect
            {
                BlurRadius = 6,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.32,
                Color = Colors.Black
            }
        };

        Children.Add(track);
        Children.Add(_fill);
        Children.Add(_thumb);

        SizeChanged += (_, _) => Render();
        MouseLeftButtonDown += (_, e) =>
        {
            CaptureMouse();
            UpdateFrom(e.GetPosition(this));
            e.Handled = true;
        };
        MouseMove += (_, e) =>
        {
            if (IsMouseCaptured) UpdateFrom(e.GetPosition(this));
        };
        MouseLeftButtonUp += (_, e) =>
        {
            if (IsMouseCaptured) ReleaseMouseCapture();
            e.Handled = true;
        };
    }

    public void SetValue(int v, bool raise = false)
    {
        Value = Math.Clamp(v, Minimum, Maximum);
        Render();
        if (raise) Changed?.Invoke(Value);
    }

    private void UpdateFrom(Point p)
    {
        double usable = ActualWidth - _thumbDia;
        if (usable <= 0) return;
        double ratio = Math.Clamp((p.X - _thumbDia / 2) / usable, 0, 1);
        int v = (int)Math.Round(Minimum + ratio * (Maximum - Minimum));
        if (v == Value) return;
        Value = v;
        Render();
        Changed?.Invoke(Value);
    }

    private void Render()
    {
        double usable = ActualWidth - _thumbDia;
        if (usable <= 0) return;
        double ratio = (Value - Minimum) / (double)(Maximum - Minimum);
        double pos = ratio * usable;
        _thumb.Margin = new Thickness(pos, 0, 0, 0);
        _fill.Width = Math.Max(0, pos + _thumbDia / 2);
    }
}
