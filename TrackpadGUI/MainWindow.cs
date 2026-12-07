using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Runtime.Versioning;
using System.Diagnostics;
using Microsoft.Win32;

namespace TrackpadGUI;

/// <summary>
/// 触控板控制界面主窗口。
/// 纯代码构建 WPF UI（不依赖 XAML），支持深浅色自适应。
/// </summary>
[SupportedOSPlatform("windows")]
public class MainWindow : Window
{
    // ---- 配色（支持深浅色） ----
    private static bool IsDark
    {
        get
        {
            var v = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return v is int i && i == 0;
        }
    }

    private static SolidColorBrush BgBrush => new(IsDark
        ? Color.FromRgb(0x1B, 0x1B, 0x1F) : Color.FromRgb(0xF6, 0xF8, 0xFB));
    private static SolidColorBrush CardBrush => new(IsDark
        ? Color.FromRgb(0x27, 0x27, 0x2B) : Colors.White);
    private static SolidColorBrush InkBrush => new(IsDark
        ? Color.FromRgb(0xE8, 0xE8, 0xEA) : Color.FromRgb(0x1F, 0x27, 0x33));
    private static SolidColorBrush SubBrush => new(IsDark
        ? Color.FromRgb(0x9A, 0x9A, 0xA0) : Color.FromRgb(0x5B, 0x67, 0x75));
    private static SolidColorBrush LineBrush => new(IsDark
        ? Color.FromRgb(0x3A, 0x3A, 0x3F) : Color.FromRgb(0xE3, 0xE8, 0xEF));
    private static SolidColorBrush AccentBrush => new(Color.FromRgb(0x2B, 0x6D, 0xE8));
    private static SolidColorBrush GreenBrush => new(Color.FromRgb(0x0E, 0x9F, 0x6E));
    private static SolidColorBrush OrangeBrush => new(Color.FromRgb(0xD9, 0x77, 0x06));
    private static SolidColorBrush RedBrush => new(Color.FromRgb(0xDC, 0x26, 0x26));

    // ---- 控件引用 ----
    private ComboBox _threeFinger = null!;
    private ComboBox _fourFinger = null!;
    private Slider _speed = null!;
    private TextBlock _speedLabel = null!;
    private CheckBox _naturalScroll = null!;
    private CheckBox _taps = null!;
    private CheckBox _twoFingerTap = null!;
    private CheckBox _tapAndDrag = null!;
    private CheckBox _zoom = null!;
    private CheckBox _pan = null!;
    private CheckBox _leaveOnMouse = null!;
    private CheckBox _rightZone = null!;
    private CheckBox _edgy = null!;
    private ComboBox _aap = null!;
    private TextBlock _statusText = null!;
    private TextBlock _statusDetail = null!;
    private Border _statusBanner = null!;
    private bool _loading = true;

    public MainWindow()
    {
        Title = "触控板手势控制台 · MacBook on Windows";
        Width = 880;
        Height = 760;
        MinWidth = 720;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = BgBrush;
        FontFamily = new FontFamily(
            "-apple-system, BlinkMacSystemFont, \"Segoe UI\", \"PingFang SC\", " +
            "\"Microsoft YaHei\", system-ui, sans-serif");
        FontSize = 13;

        Content = BuildUI();
        LoadConfig();
        RefreshStatus();
        _loading = false;
    }

    // ============ UI 构建 ============

    private UIElement BuildUI()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // header
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // body
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // footer

        root.Children.Add(BuildHeader());
        Grid.SetRow(root.Children[0], 0);

        var body = BuildBody();
        root.Children.Add(body);
        Grid.SetRow(body, 1);

        root.Children.Add(BuildFooter());
        Grid.SetRow(root.Children[2], 2);

        return root;
    }

    private UIElement BuildHeader()
    {
        var border = new Border
        {
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(28, 20, 28, 20)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var title = new TextBlock
        {
            Text = "触控板手势控制台",
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush
        };
        var sub = new TextBlock
        {
            Text = "MacBook 触控板 · Windows Precision Touchpad",
            FontSize = 12,
            Foreground = SubBrush,
            Margin = new Thickness(0, 4, 0, 0)
        };
        titleStack.Children.Add(title);
        titleStack.Children.Add(sub);
        grid.Children.Add(titleStack);
        Grid.SetColumn(titleStack, 0);

        // 状态徽章
        _statusBanner = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 7, 14, 7),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(30, 0x0E, 0x9F, 0x6E))
        };
        _statusText = new TextBlock
        {
            Text = "检测中...",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = GreenBrush
        };
        _statusBanner.Child = _statusText;
        grid.Children.Add(_statusBanner);
        Grid.SetColumn(_statusBanner, 1);

        border.Child = grid;
        return border;
    }

    private UIElement BuildBody()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(28, 20, 28, 20)
        };

        var stack = new StackPanel();

        // 状态详情
        _statusDetail = new TextBlock
        {
            Foreground = SubBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 18)
        };
        stack.Children.Add(_statusDetail);

        // ---- 预设 ----
        stack.Children.Add(BuildSectionTitle("快捷预设", "一键套用常用配置"));
        stack.Children.Add(BuildPresetCards());

        // ---- 核心：多指手势 ----
        stack.Children.Add(BuildSectionTitle("多指手势", "Win10 只能整体选择模式（系统限制）"));

        _fourFinger = BuildCombo(
            ("切换桌面 + 显示桌面  ← 你的核心需求", TouchpadConfig.SlideMode.SwitchDesktopAndDesktop),
            ("切换应用 + 显示桌面", TouchpadConfig.SlideMode.SwitchAppAndDesktop),
            ("音频和音量", TouchpadConfig.SlideMode.AudioAndVolume),
            ("无", TouchpadConfig.SlideMode.None));
        stack.Children.Add(BuildSettingRow(
            "四指滑动", "四指左右滑切换虚拟桌面，四指上下滑显示桌面", _fourFinger));

        _threeFinger = BuildCombo(
            ("切换应用 + 显示桌面  ← 近似 Mission Control", TouchpadConfig.SlideMode.SwitchAppAndDesktop),
            ("切换桌面 + 显示桌面", TouchpadConfig.SlideMode.SwitchDesktopAndDesktop),
            ("音频和音量", TouchpadConfig.SlideMode.AudioAndVolume),
            ("无", TouchpadConfig.SlideMode.None));
        stack.Children.Add(BuildSettingRow(
            "三指滑动", "三指左右滑切换窗口，三指上下滑任务视图/桌面", _threeFinger));

        // ---- 指针与滚动 ----
        stack.Children.Add(BuildSectionTitle("指针与滚动", null));

        var speedPanel = new StackPanel { Width = 260 };
        _speed = new Slider
        {
            Minimum = 1, Maximum = 20, TickFrequency = 1,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        _speed.ValueChanged += (_, _) =>
        {
            _speedLabel.Text = ((int)_speed.Value).ToString();
            if (!_loading) TouchpadConfig.CursorSpeed = (int)_speed.Value;
        };
        _speedLabel = new TextBlock
        {
            FontWeight = FontWeights.SemiBold,
            Foreground = AccentBrush,
            Width = 30,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var speedRow = new StackPanel { Orientation = Orientation.Horizontal };
        speedRow.Children.Add(_speed);
        speedRow.Children.Add(_speedLabel);
        speedPanel.Children.Add(speedRow);
        stack.Children.Add(BuildSettingRow("指针速度", "范围 1-20，默认 10", speedPanel));

        _naturalScroll = BuildCheck("自然滚动（手指往下推，内容往下走，macOS 默认）",
            v => TouchpadConfig.ScrollDirection = v ? 0 : 1);
        stack.Children.Add(BuildSettingRow("滚动方向", null, _naturalScroll));

        _aap = BuildCombo(
            ("高（最灵敏）", TouchpadConfig.AapLevel.High),
            ("中（推荐）", TouchpadConfig.AapLevel.Medium),
            ("低", TouchpadConfig.AapLevel.Low),
            ("关闭", TouchpadConfig.AapLevel.Off));
        stack.Children.Add(BuildSettingRow("防误触", "手掌误触抑制强度", _aap));

        // ---- 轻点与区域 ----
        stack.Children.Add(BuildSectionTitle("轻点与区域", null));

        _taps = BuildCheck("轻点触控板即点击", v => TouchpadConfig.TapsEnabled = v);
        stack.Children.Add(BuildSettingRow("轻点点击", null, _taps));

        _twoFingerTap = BuildCheck("双指轻点 = 鼠标右键", v => TouchpadConfig.TwoFingerTapEnabled = v);
        stack.Children.Add(BuildSettingRow("双指轻点", null, _twoFingerTap));

        _tapAndDrag = BuildCheck("双击并拖动以多选", v => TouchpadConfig.TapAndDrag = v);
        stack.Children.Add(BuildSettingRow("轻点并拖动", null, _tapAndDrag));

        _rightZone = BuildCheck("右下角按下 = 右键", v => TouchpadConfig.RightClickZoneEnabled = v);
        stack.Children.Add(BuildSettingRow("右下角右键区", null, _rightZone));

        // ---- 双指 ----
        stack.Children.Add(BuildSectionTitle("双指功能", null));

        _pan = BuildCheck("双指滚动", v => TouchpadConfig.PanEnabled = v);
        stack.Children.Add(BuildSettingRow("双指滚动", null, _pan));

        _zoom = BuildCheck("双指捏合缩放", v => TouchpadConfig.ZoomEnabled = v);
        stack.Children.Add(BuildSettingRow("双指缩放", null, _zoom));

        _edgy = BuildCheck("屏幕边缘手势", v => TouchpadConfig.EnableEdgy = v);
        stack.Children.Add(BuildSettingRow("边缘手势", null, _edgy));

        _leaveOnMouse = BuildCheck("连接鼠标时保持触控板开启", v => TouchpadConfig.LeaveOnWithMouse = v);
        stack.Children.Add(BuildSettingRow("鼠标共存", null, _leaveOnMouse));

        scroll.Content = stack;
        return scroll;
    }

    private UIElement BuildFooter()
    {
        var border = new Border
        {
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(28, 16, 28, 16)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(BuildButton("打开系统触摸板设置", OnOpenSettings, primary: false));
        left.Children.Add(BuildButton("导出配置", OnExport, primary: false, margin: 10));
        left.Children.Add(BuildButton("刷新状态", OnRefresh, primary: false));
        grid.Children.Add(left);
        Grid.SetColumn(left, 0);

        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(BuildButton("恢复 Windows 默认", OnWindowsPreset, primary: false));
        right.Children.Add(BuildButton("应用 macOS 手势", OnMacPreset, primary: true, margin: 10));
        grid.Children.Add(right);
        Grid.SetColumn(right, 1);

        border.Child = grid;
        return border;
    }

    // ============ 组件工厂 ============

    private UIElement BuildSectionTitle(string title, string? hint)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 18, 0, 10) };
        var t = new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush
        };
        stack.Children.Add(t);
        if (hint != null)
        {
            stack.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11.5,
                Foreground = SubBrush,
                Margin = new Thickness(0, 3, 0, 0)
            });
        }
        return stack;
    }

    private UIElement BuildPresetCards()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        for (int i = 0; i < 3; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition
            { Width = new GridLength(1, GridUnitType.Star) });

        var cards = new[]
        {
            ("macOS 手势", "四指切桌面 · 自然滚动", GreenBrush, (Action)OnMacPreset, true),
            ("Windows 默认", "系统原生默认行为", AccentBrush, (Action)OnWindowsPreset, false),
            ("极简防误触", "关闭所有多指手势", OrangeBrush, (Action)OnMinimalPreset, false)
        };

        for (int i = 0; i < cards.Length; i++)
        {
            var (name, desc, color, action, recommended) = cards[i];
            var card = BuildPresetCard(name, desc, color, action, recommended);
            grid.Children.Add(card);
            Grid.SetColumn(card, i);
            if (i > 0) card.Margin = new Thickness(12, 0, 0, 0);
        }
        return grid;
    }

    private FrameworkElement BuildPresetCard(string name, string desc,
        SolidColorBrush accent, Action action, bool recommended)
    {
        var border = new Border
        {
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 14, 16, 14),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Width = 3,
            Background = accent,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 0, 12, 0)
        };
        grid.Children.Add(bar);
        Grid.SetColumn(bar, 0);

        var stack = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush
        });
        if (recommended)
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(28, 0x0E, 0x9F, 0x6E)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock
            {
                Text = "推荐",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = GreenBrush
            };
            titleRow.Children.Add(badge);
        }
        stack.Children.Add(titleRow);
        stack.Children.Add(new TextBlock
        {
            Text = desc,
            FontSize = 11.5,
            Foreground = SubBrush,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        grid.Children.Add(stack);
        Grid.SetColumn(stack, 1);

        border.Child = grid;
        border.MouseLeftButtonUp += (_, _) => action();
        border.MouseEnter += (_, _) => border.BorderBrush = accent;
        border.MouseLeave += (_, _) => border.BorderBrush = LineBrush;
        return border;
    }

    private UIElement BuildSettingRow(string label, string? hint, UIElement control)
    {
        var border = new Border
        {
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = InkBrush
        });
        if (hint != null)
        {
            textStack.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11,
                Foreground = SubBrush,
                Margin = new Thickness(0, 3, 12, 0),
                TextWrapping = TextWrapping.Wrap
            });
        }
        grid.Children.Add(textStack);
        Grid.SetColumn(textStack, 0);

        var ctrlWrap = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        ctrlWrap.Children.Add(control);
        grid.Children.Add(ctrlWrap);
        Grid.SetColumn(ctrlWrap, 1);

        border.Child = grid;
        return border;
    }

    private ComboBox BuildCombo(params (string Label, object Value)[] items)
    {
        var cb = new ComboBox
        {
            Width = 300,
            FontSize = 12.5,
            Padding = new Thickness(8, 5, 8, 5)
        };
        foreach (var (label, value) in items)
            cb.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        cb.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            if (cb.SelectedItem is ComboBoxItem item && item.Tag != null)
                ApplyComboValue(cb, item.Tag);
        };
        return cb;
    }

    private void ApplyComboValue(ComboBox cb, object value)
    {
        if (ReferenceEquals(cb, _threeFinger))
            TouchpadConfig.ThreeFinger = (TouchpadConfig.SlideMode)value;
        else if (ReferenceEquals(cb, _fourFinger))
            TouchpadConfig.FourFinger = (TouchpadConfig.SlideMode)value;
        else if (ReferenceEquals(cb, _aap))
            TouchpadConfig.AapThreshold = (TouchpadConfig.AapLevel)value;
    }

    private CheckBox BuildCheck(string label, Action<bool> onChange)
    {
        var cb = new CheckBox
        {
            Content = label,
            FontSize = 12.5,
            Foreground = InkBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        cb.Checked += (_, _) => { if (!_loading) onChange(true); };
        cb.Unchecked += (_, _) => { if (!_loading) onChange(false); };
        return cb;
    }

    private FrameworkElement BuildButton(string text, Action onClick,
        bool primary = false, double margin = 0)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 12.5,
            Padding = new Thickness(16, 8, 16, 8),
            Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(1)
        };

        if (primary)
        {
            btn.Background = AccentBrush;
            btn.Foreground = Brushes.White;
            btn.BorderBrush = AccentBrush;
            btn.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            btn.Background = CardBrush;
            btn.Foreground = InkBrush;
            btn.BorderBrush = LineBrush;
        }

        if (margin > 0) btn.Margin = new Thickness(margin, 0, 0, 0);
        btn.Click += (_, _) => onClick();

        // 圆角模板
        var template = new ControlTemplate(typeof(Button));
        var factory = new FrameworkElementFactory(typeof(Border));
        factory.SetBinding(Border.BackgroundProperty,
            new System.Windows.Data.Binding("Background")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetBinding(Border.BorderBrushProperty,
            new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetBinding(Border.BorderThicknessProperty,
            new System.Windows.Data.Binding("BorderThickness")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        cp.SetBinding(ContentPresenter.MarginProperty,
            new System.Windows.Data.Binding("Padding")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.AppendChild(cp);
        template.VisualTree = factory;
        btn.Template = template;

        return btn;
    }

    // ============ 数据加载 ============

    private void LoadConfig()
    {
        _loading = true;
        try
        {
            SelectCombo(_fourFinger, (int)TouchpadConfig.FourFinger);
            SelectCombo(_threeFinger, (int)TouchpadConfig.ThreeFinger);
            SelectCombo(_aap, (int)TouchpadConfig.AapThreshold);

            _speed.Value = TouchpadConfig.CursorSpeed;
            _speedLabel.Text = TouchpadConfig.CursorSpeed.ToString();

            _naturalScroll.IsChecked = TouchpadConfig.ScrollDirection == 0;
            _taps.IsChecked = TouchpadConfig.TapsEnabled;
            _twoFingerTap.IsChecked = TouchpadConfig.TwoFingerTapEnabled;
            _tapAndDrag.IsChecked = TouchpadConfig.TapAndDrag;
            _zoom.IsChecked = TouchpadConfig.ZoomEnabled;
            _pan.IsChecked = TouchpadConfig.PanEnabled;
            _leaveOnMouse.IsChecked = TouchpadConfig.LeaveOnWithMouse;
            _rightZone.IsChecked = TouchpadConfig.RightClickZoneEnabled;
            _edgy.IsChecked = TouchpadConfig.EnableEdgy;
        }
        finally
        {
            _loading = false;
        }
    }

    private void SelectCombo(ComboBox cb, int value)
    {
        foreach (ComboBoxItem item in cb.Items)
        {
            if (item.Tag != null && Convert.ToInt32(item.Tag) == value)
            {
                cb.SelectedItem = item;
                return;
            }
        }
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
    }

    private void RefreshStatus()
    {
        var st = TouchpadConfig.GetStatus();

        if (st.DriverInstalled && st.IsPrecisionTouchpad)
        {
            _statusText.Text = "● 精确式触控板已就绪";
            _statusText.Foreground = GreenBrush;
            _statusBanner.Background = new SolidColorBrush(Color.FromArgb(30, 0x0E, 0x9F, 0x6E));
            _statusDetail.Text = $"驱动：{st.DriverName} {st.DriverVersion}（{st.InfName}）" +
                                 "  ·  所有手势配置即时生效，无需重启。";
        }
        else if (st.DriverInstalled && !st.IsPrecisionTouchpad)
        {
            _statusText.Text = "⚠ 需要重启";
            _statusText.Foreground = OrangeBrush;
            _statusBanner.Background = new SolidColorBrush(Color.FromArgb(30, 0xD9, 0x77, 0x06));
            _statusDetail.Text = $"驱动已安装（{st.DriverName} {st.DriverVersion}），" +
                                 "但系统尚未生成精确式触控板设置项 —— 请重启电脑后本工具的全部选项才生效。";
        }
        else
        {
            _statusText.Text = "✕ 驱动未安装";
            _statusText.Foreground = RedBrush;
            _statusBanner.Background = new SolidColorBrush(Color.FromArgb(30, 0xDC, 0x26, 0x26));
            _statusDetail.Text = "未检测到精确式触控板驱动。请先运行安装程序（Install.bat），" +
                                 "装完重启后本工具即可生效。";
        }
    }

    // ============ 事件处理 ============

    private void OnMacPreset()
    {
        TouchpadConfig.ApplyMacPreset();
        LoadConfig();
        Notify("已应用 macOS 手势预设：四指切桌面 + 自然滚动");
    }

    private void OnWindowsPreset()
    {
        TouchpadConfig.ApplyWindowsPreset();
        LoadConfig();
        Notify("已恢复 Windows 默认配置");
    }

    private void OnMinimalPreset()
    {
        TouchpadConfig.ApplyMinimalPreset();
        LoadConfig();
        Notify("已应用极简预设：关闭所有多指手势");
    }

    private void OnOpenSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:devices-touchpad")
            { UseShellExecute = true });
        }
        catch
        {
            Notify("无法打开系统设置");
        }
    }

    private void OnExport()
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                FileName = $"touchpad-config-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
                Filter = "文本文件 (*.txt)|*.txt"
            };
            if (dlg.ShowDialog() == true)
            {
                File.WriteAllText(dlg.FileName, TouchpadConfig.ExportToText());
                Notify($"配置已导出到 {dlg.FileName}");
            }
        }
        catch (Exception ex)
        {
            Notify($"导出失败：{ex.Message}");
        }
    }

    private void OnRefresh()
    {
        RefreshStatus();
        LoadConfig();
        Notify("状态已刷新");
    }

    private void Notify(string msg)
    {
        // 底部状态栏提示（用标题闪烁实现轻量反馈）
        var orig = Title;
        Title = $"✓ {msg}";
        var timer = new System.Windows.Threading.DispatcherTimer
        { Interval = TimeSpan.FromSeconds(2.2) };
        timer.Tick += (_, _) => { Title = orig; timer.Stop(); };
        timer.Start();
    }
}
