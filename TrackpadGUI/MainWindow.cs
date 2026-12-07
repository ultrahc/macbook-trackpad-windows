using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace TrackpadGUI;

/// <summary>
/// 触控板设置主窗口 —— macOS「系统设置 › 触控板」风格 + 毛玻璃。
///
/// 设计原则（用户要求：把理解界面的难度降到最低）：
///   1. 一行只做一件事：左边一句大白话，右边一个控件。去掉所有注册表路径、长篇警告。
///   2. 用苹果的词汇：自然滚动 / 轻点 / 双指 / 四指。不用「ScrollDirection」这种黑话。
///   3. 改完自动生效 —— 去掉「立即生效」按钮，裸写注册表不通知 PTP 引擎的问题
///      由后台自动重启触控板设备节点解决（实测有效），用户只看到一句轻提示。
///   4. 预设做成顶部一个分段器，一键切换，不铺三张大卡片。
/// </summary>
[SupportedOSPlatform("windows")]
public class MainWindow : Window
{
    // ---------- 配色 token（浅/深自适应） ----------
    private static readonly bool Dark = ReadDark();

    private static bool ReadDark()
    {
        try
        {
            var v = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return v is int i && i == 0;
        }
        catch { return false; }
    }

    private static SolidColorBrush Argb(byte a, byte r, byte g, byte b) =>
        new(Color.FromArgb(a, r, g, b));

    // ---------- 视效模式 ----------
    private bool _liquid;                     // true = 液态玻璃，false = 毛玻璃
    private const string AppKey = @"Software\TrackpadGUI";

    /// <summary>液态玻璃透镜带宽 / 折射强度（逻辑单位，渲染时按 DPI 换算）</summary>
    private const double LiquidRim = 64;
    private const double LiquidStrength = 58;

    private static bool ReadLiquid()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(AppKey);
            return k?.GetValue("LiquidGlass") is int v && v == 1;
        }
        catch { return false; }
    }

    private static void WriteLiquid(bool v)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(AppKey);
            k.SetValue("LiquidGlass", v ? 1 : 0, RegistryValueKind.DWord);
        }
        catch { /* 存不上就用默认值 */ }
    }

    // ---------- 配色 token（浅/深 × 毛玻璃/液态玻璃） ----------
    /// <summary>窗口磨砂层：毛玻璃压得厚（保可读），液态玻璃也压到五成 —— 背景是真实桌面截图，
    /// 太透会让桌面文字和界面文字打架（实测：0x34 时根本读不下去）</summary>
    private SolidColorBrush WindowTint => _liquid
        ? (Dark ? Argb(0x96, 0x1C, 0x1C, 0x1E) : Argb(0x8E, 0xF4, 0xF5, 0xF8))
        : (Dark ? Argb(0xC4, 0x1C, 0x1C, 0x1E) : Argb(0xC8, 0xF4, 0xF5, 0xF8));

    private SolidColorBrush CardBrush => _liquid
        ? (Dark ? Argb(0x5A, 0xFF, 0xFF, 0xFF) : Argb(0x9C, 0xFF, 0xFF, 0xFF))
        : (Dark ? Argb(0x30, 0xFF, 0xFF, 0xFF) : Argb(0xC0, 0xFF, 0xFF, 0xFF));

    private SolidColorBrush CardBorder => _liquid
        ? (Dark ? Argb(0x66, 0xFF, 0xFF, 0xFF) : Argb(0xD0, 0xFF, 0xFF, 0xFF))
        : (Dark ? Argb(0x44, 0xFF, 0xFF, 0xFF) : Argb(0xE0, 0xFF, 0xFF, 0xFF));

    private static SolidColorBrush InkBrush => Dark
        ? new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF))
        : new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x16));

    /// <summary>次要文字：原先 60% 太淡（用户反馈「辨识度差」），提到 78%</summary>
    private static SolidColorBrush SubBrush => Dark
        ? Argb(0xC8, 0xEB, 0xEB, 0xF5)
        : Argb(0xC8, 0x3C, 0x3C, 0x43);

    /// <summary>分组小标题：比正文次要色再重一档，保证在玻璃上一眼能定位</summary>
    private static SolidColorBrush SectionBrush => Dark
        ? Argb(0xE6, 0xF5, 0xF5, 0xF7)
        : Argb(0xE6, 0x1D, 0x1D, 0x1F);

    private static SolidColorBrush SepBrush => Dark
        ? Argb(0x2E, 0xFF, 0xFF, 0xFF)
        : Argb(0x24, 0x3C, 0x3C, 0x43);

    private static SolidColorBrush SegTrackBrush => Dark
        ? Argb(0x38, 0xFF, 0xFF, 0xFF)
        : Argb(0x2E, 0x3C, 0x3C, 0x43);

    private static SolidColorBrush SegSelBrush => Dark
        ? Argb(0x66, 0xFF, 0xFF, 0xFF)
        : Argb(0xFF, 0xFF, 0xFF, 0xFF);

    private static SolidColorBrush GhostBrush => Dark
        ? Argb(0x30, 0xFF, 0xFF, 0xFF)
        : Argb(0x80, 0xFF, 0xFF, 0xFF);

    private static SolidColorBrush AccentBrush => new(Color.FromRgb(0x0A, 0x84, 0xFF));
    private static SolidColorBrush GreenBrush => new(Color.FromRgb(0x30, 0xD1, 0x58));
    private static SolidColorBrush OrangeBrush => new(Color.FromRgb(0xFF, 0x9F, 0x0A));
    private static SolidColorBrush RedBrush => new(Color.FromRgb(0xFF, 0x45, 0x3A));

    /// <summary>窗口圆角：液态玻璃用更大的胶囊感圆角</summary>
    private double PanelRadius => _liquid ? 24 : 14;
    private double CardRadius => _liquid ? 20 : 12;

    // ---------- 控件引用 ----------
    private Image _backdrop = null!;
    private GlassToggle _naturalTp = null!;
    private GlassToggle _naturalMouse = null!;
    private GlassToggle _pan = null!;
    private GlassToggle _zoom = null!;
    private GlassToggle _taps = null!;
    private GlassToggle _twoFingerTap = null!;
    private GlassToggle _tapAndDrag = null!;
    private GlassToggle _rightZone = null!;
    private GlassToggle _leaveOnMouse = null!;
    private GlassToggle _edgy = null!;
    private Segmented _fourFinger = null!;
    private Segmented _threeFinger = null!;
    private Segmented _aap = null!;
    private Segmented _presets = null!;
    private Segmented _effectSwitch = null!;
    private GlassSlider _speed = null!;
    private TextBlock _speedLabel = null!;
    private TextBlock _statusPillText = null!;
    private Border _statusPill = null!;
    private TextBlock _footerText = null!;
    private Border _toast = null!;
    private TextBlock _toastText = null!;

    private bool _loading = true;
    private double _dpiScale = 1.0;
    private double _availH = 1100;
    private double _waTop = 0;
    private ScrollViewer _scroll = null!;
    private StackPanel _bodyStack = null!;
    private const double ShadowInset = 20;

    private readonly DispatcherTimer _applyTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _backdropTimer = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private DispatcherTimer? _toastTimer;

    // ---------- Win32 ----------
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out RECT pvParam, uint fWinIni);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private const uint SPI_GETWORKAREA = 0x0030;

    public MainWindow()
    {
        Title = "触控板 · Trackpad";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        Width = 760;      // 含四周留给阴影的 20px 透明边距
        Height = 1100;    // 先给最大，Loaded 时按内容实际高度收紧（FitHeight）
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
        FontSize = 13;

        _applyTimer.Tick += (_, _) => { _applyTimer.Stop(); ApplyNow(); };
        // 拖动窗口时 CPU 烘焙折射很贵，节流到 70ms 一次
        _backdropTimer.Tick += (_, _) => { _backdropTimer.Stop(); RefreshBackdrop(); };

        _liquid = ReadLiquid();
        Content = BuildRoot();
        LoadConfig();
        RefreshStatus();
        _loading = false;

        LocationChanged += (_, _) => ScheduleBackdrop();
        Activated += (_, _) => RefreshBackdrop();
        StateChanged += (_, _) => RefreshBackdrop();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += (_, _) => Dispatcher.InvokeAsync(FitHeight, DispatcherPriority.Background);
    }

    /// <summary>
    /// 窗口高度贴合内容：先用最大高度量出「外壳」高度，再按卡片实际高度收紧。
    /// 小屏放不下时保持最大高度，靠细滚动条兜底。
    /// </summary>
    private void FitHeight()
    {
        try
        {
            if (_scroll == null || _bodyStack == null) return;
            double chrome = ActualHeight - _scroll.ViewportHeight;
            double need = chrome + _bodyStack.DesiredSize.Height + 6;
            double h = Math.Clamp(need, 480, _availH);
            if (Math.Abs(h - ActualHeight) < 1) return;

            Height = h;
            Top = _waTop + Math.Max(0, (_availH + 24 - h) / 2);
            RefreshBackdrop();
        }
        catch { /* 贴合失败就保持默认高度 */ }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            uint dpi = GetDpiForWindow(hwnd);
            _dpiScale = dpi > 0 ? dpi / 96.0 : 1.0;

            // 按工作区钳制窗口，避免小屏 / 高缩放下超出屏幕
            if (SystemParametersInfo(SPI_GETWORKAREA, 0, out RECT wa, 0))
            {
                double availW = (wa.Right - wa.Left) / _dpiScale - 24;
                _availH = Math.Max(460, (wa.Bottom - wa.Top) / _dpiScale - 24);
                _waTop = wa.Top / _dpiScale;
                Width = Math.Min(Width, Math.Max(560, availW));
                Height = _availH;
            }
        }
        catch { /* 钳制失败用默认值 */ }

        RefreshBackdrop();
    }

    // ============ 背景（毛玻璃 / 液态玻璃） ============

    /// <summary>拖动窗口时节流刷新背景（液态玻璃要 CPU 烘焙折射，不能每帧跑）</summary>
    private void ScheduleBackdrop()
    {
        _backdropTimer.Stop();
        _backdropTimer.Start();
    }

    private void RefreshBackdrop()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero || _backdrop == null) return;

            ImageSource? img = _liquid
                ? Backdrop.BuildLiquid(hwnd, ShadowInset, _dpiScale,
                    PanelRadius, LiquidRim, LiquidStrength)
                : Backdrop.CropFrosted(hwnd, ShadowInset, _dpiScale);

            if (img != null) _backdrop.Source = img;
        }
        catch { /* 忽略 */ }
    }

    /// <summary>切换视效：整棵树重建（磨砂层/圆角/着色器都要换）</summary>
    private void SetLiquid(bool v)
    {
        if (_liquid == v) return;
        _liquid = v;
        WriteLiquid(v);
        Content = BuildRoot();
        LoadConfig();
        RefreshStatus();
        RefreshBackdrop();
        Dispatcher.InvokeAsync(FitHeight, DispatcherPriority.Background);
        Toast(v ? "已切换到液态玻璃" : "已切换到毛玻璃");
    }

    // ============ UI 构建 ============

    private UIElement BuildRoot()
    {
        var outer = new Border
        {
            Margin = new Thickness(ShadowInset),
            Background = Brushes.Transparent,
            Effect = new DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 5,
                Direction = 270,
                Opacity = 0.30,
                Color = Colors.Black
            }
        };

        var panel = new RoundedBorder
        {
            CornerRadius = new CornerRadius(PanelRadius),
            Background = WindowTint,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1)
        };

        var layer = new Grid();
        _backdrop = new Image
        {
            Stretch = Stretch.Fill,
            IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_backdrop, BitmapScalingMode.Linear);
        layer.Children.Add(_backdrop);

        // ⚠️ 磨砂层必须盖在模糊背景【之上】，否则背景会把它整个盖掉，
        //    浅色主题下深色字直接压在深色桌面上 → 标题几乎看不清（实测踩坑）
        layer.Children.Add(new Border { Background = WindowTint, IsHitTestVisible = false });

        if (_liquid)
        {
            // 表面斜向光泽（sheen）：135° 一道高光
            var sheen = new Border
            {
                CornerRadius = new CornerRadius(PanelRadius),
                IsHitTestVisible = false,
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF), 0.00),
                        new GradientStop(Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF), 0.32),
                        new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.60)
                    }
                }
            };
            layer.Children.Add(sheen);

            // 边缘内发光：把一圈粗描边模糊掉，画出玻璃厚度
            var glow = new Border
            {
                CornerRadius = new CornerRadius(PanelRadius),
                IsHitTestVisible = false,
                BorderThickness = new Thickness(10),
                BorderBrush = new SolidColorBrush(Color.FromArgb(Dark ? (byte)0x38 : (byte)0x70, 0xFF, 0xFF, 0xFF)),
                Effect = new BlurEffect { Radius = 9, KernelType = KernelType.Gaussian }
            };
            layer.Children.Add(glow);

            // 1.5px 不对称镜边：左上最亮，右下最弱
            var rim = new Border
            {
                CornerRadius = new CornerRadius(PanelRadius),
                IsHitTestVisible = false,
                BorderThickness = new Thickness(1.5),
                BorderBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF), 0.00),
                        new GradientStop(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF), 0.45),
                        new GradientStop(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 1.00)
                    }
                }
            };
            layer.Children.Add(rim);
        }

        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // header
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // presets
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // body
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // footer

        var header = BuildHeader();
        content.Children.Add(header);
        Grid.SetRow(header, 0);

        var presets = BuildPresets();
        content.Children.Add(presets);
        Grid.SetRow(presets, 1);

        var body = BuildBody();
        content.Children.Add(body);
        Grid.SetRow(body, 2);

        var footer = BuildFooter();
        content.Children.Add(footer);
        Grid.SetRow(footer, 3);

        // 轻提示浮层
        _toastText = new TextBlock
        {
            FontSize = 12.5,
            Foreground = InkBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _toast = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 8, 16, 8),
            Background = Dark ? Argb(0xE0, 0x2C, 0x2C, 0x2E) : Argb(0xF0, 0xFF, 0xFF, 0xFF),
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 64),
            Opacity = 0,
            IsHitTestVisible = false,
            Effect = new DropShadowEffect
            {
                BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = 0.22, Color = Colors.Black
            },
            Child = _toastText
        };
        content.Children.Add(_toast);
        Grid.SetRow(_toast, 3);

        layer.Children.Add(content);
        panel.Child = layer;
        outer.Child = panel;
        return outer;
    }

    private UIElement BuildHeader()
    {
        var border = new Border
        {
            Padding = new Thickness(22, 16, 16, 10),
            Background = Brushes.Transparent
        };
        border.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });  // 视效切换
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });  // 状态胶囊
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });  // 关闭

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = "触控板",
            FontSize = 21,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = "MacBook 触控板 · Windows",
            FontSize = 11.5,
            Foreground = SubBrush,
            Margin = new Thickness(0, 2, 0, 0)
        });
        grid.Children.Add(titleStack);
        Grid.SetColumn(titleStack, 0);

        // 视效切换：毛玻璃 ↔ 液态玻璃
        _effectSwitch = new Segmented(SegSelBrush, InkBrush, SubBrush,
            ("毛玻璃", false), ("液态玻璃", true));
        _effectSwitch.SelectValue(_liquid);
        _effectSwitch.Changed += v => SetLiquid(Convert.ToBoolean(v));
        var effectTrack = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = SegTrackBrush,
            Padding = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Child = _effectSwitch
        };
        grid.Children.Add(effectTrack);
        Grid.SetColumn(effectTrack, 1);

        // 状态胶囊
        _statusPillText = new TextBlock
        {
            Text = "检测中…",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = GreenBrush
        };
        _statusPill = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 4, 10, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            Background = Argb(0x26, 0x30, 0xD1, 0x58),
            Child = _statusPillText
        };
        grid.Children.Add(_statusPill);
        Grid.SetColumn(_statusPill, 2);

        // 关闭按钮
        var closeText = new TextBlock
        {
            Text = "✕",
            FontSize = 13,
            Foreground = SubBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var close = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = GhostBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Child = closeText
        };
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Close(); };
        close.MouseEnter += (_, _) => closeText.Foreground = InkBrush;
        close.MouseLeave += (_, _) => closeText.Foreground = SubBrush;
        grid.Children.Add(close);
        Grid.SetColumn(close, 3);

        border.Child = grid;
        return border;
    }

    private UIElement BuildPresets()
    {
        var border = new Border { Padding = new Thickness(18, 0, 18, 10) };

        var track = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = SegTrackBrush,
            Padding = new Thickness(2)
        };

        _presets = new Segmented(SegSelBrush, InkBrush, SubBrush,
            ("macOS 手势", 0),
            ("Windows 默认", 1),
            ("极简防误触", 2));
        _presets.Changed += v => ApplyPreset(Convert.ToInt32(v));
        track.Child = _presets;
        border.Child = track;
        return border;
    }

    private UIElement BuildBody()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(18, 2, 14, 6)
        };
        scroll.Resources.Add(typeof(ScrollBar), ThinScrollBarStyle());
        _scroll = scroll;

        var stack = new StackPanel();
        _bodyStack = stack;

        // ---- 滚动与缩放 ----
        _naturalTp = new GlassToggle();
        _naturalTp.Changed += on =>
        {
            if (_loading) return;
            TouchpadConfig.TouchpadScroll = on
                ? TouchpadConfig.ScrollMode.ScrollUpOnSwipeDown      // 自然滚动 = 内容跟手
                : TouchpadConfig.ScrollMode.ScrollDownOnSwipeDown;   // 拖动滑块
            ScheduleApply();
        };
        _naturalMouse = new GlassToggle();
        _naturalMouse.Changed += on => { if (!_loading) SetMouseNatural(on); };

        _pan = new GlassToggle();
        _pan.Changed += on => { if (!_loading) { TouchpadConfig.PanEnabled = on; ScheduleApply(); } };
        _zoom = new GlassToggle();
        _zoom.Changed += on => { if (!_loading) { TouchpadConfig.ZoomEnabled = on; ScheduleApply(); } };

        stack.Children.Add(Card("滚动与缩放",
            Row("触控板自然滚动", "关闭时：双指下滑，右侧滑块跟着往下走", _naturalTp),
            Row("鼠标自然滚动", "关闭时：滚轮向下，页面往下滚", _naturalMouse),
            Row("双指滚动", null, _pan),
            Row("双指缩放", null, _zoom)));

        // ---- 多指手势 ----
        _fourFinger = new Segmented(SegSelBrush, InkBrush, SubBrush,
            ("无", TouchpadConfig.SlideMode.None),
            ("切换应用", TouchpadConfig.SlideMode.SwitchAppAndDesktop),
            ("切换桌面", TouchpadConfig.SlideMode.SwitchDesktopAndDesktop),
            ("音量", TouchpadConfig.SlideMode.AudioAndVolume));
        _fourFinger.Changed += v =>
        {
            if (_loading) return;
            TouchpadConfig.FourFinger = (TouchpadConfig.SlideMode)v;
            ScheduleApply();
        };

        _threeFinger = new Segmented(SegSelBrush, InkBrush, SubBrush,
            ("无", TouchpadConfig.SlideMode.None),
            ("切换应用", TouchpadConfig.SlideMode.SwitchAppAndDesktop),
            ("切换桌面", TouchpadConfig.SlideMode.SwitchDesktopAndDesktop),
            ("音量", TouchpadConfig.SlideMode.AudioAndVolume));
        _threeFinger.Changed += v =>
        {
            if (_loading) return;
            TouchpadConfig.ThreeFinger = (TouchpadConfig.SlideMode)v;
            ScheduleApply();
        };

        stack.Children.Add(Card("多指手势",
            Row("四指滑动", "四指左右滑切换虚拟桌面", _fourFinger),
            Row("三指滑动", "三指左右滑切换窗口", _threeFinger)));

        // ---- 轻点 ----
        _taps = new GlassToggle();
        _taps.Changed += on => { if (!_loading) { TouchpadConfig.TapsEnabled = on; ScheduleApply(); } };
        _twoFingerTap = new GlassToggle();
        _twoFingerTap.Changed += on => { if (!_loading) { TouchpadConfig.TwoFingerTapEnabled = on; ScheduleApply(); } };
        _tapAndDrag = new GlassToggle();
        _tapAndDrag.Changed += on => { if (!_loading) { TouchpadConfig.TapAndDrag = on; ScheduleApply(); } };
        _rightZone = new GlassToggle();
        _rightZone.Changed += on => { if (!_loading) { TouchpadConfig.RightClickZoneEnabled = on; ScheduleApply(); } };

        stack.Children.Add(Card("轻点",
            Row("轻点即点击", null, _taps),
            Row("双指轻点 = 右键", null, _twoFingerTap),
            Row("双击并拖动", null, _tapAndDrag),
            Row("右下角 = 右键", null, _rightZone)));

        // ---- 指针 ----
        _speed = new GlassSlider(1, 20, 10, AccentBrush);
        _speed.Changed += v =>
        {
            _speedLabel.Text = v.ToString();
            if (!_loading) { TouchpadConfig.CursorSpeed = v; ScheduleApply(); }
        };
        _speedLabel = new TextBlock
        {
            Text = "10",
            Width = 24,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SubBrush,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        var speedPanel = new Grid { Width = 210 };
        speedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        speedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        speedPanel.Children.Add(_speed);
        Grid.SetColumn(_speed, 0);
        speedPanel.Children.Add(_speedLabel);
        Grid.SetColumn(_speedLabel, 1);

        _aap = new Segmented(SegSelBrush, InkBrush, SubBrush,
            ("关", TouchpadConfig.AapLevel.Off),
            ("低", TouchpadConfig.AapLevel.Low),
            ("中", TouchpadConfig.AapLevel.Medium),
            ("高", TouchpadConfig.AapLevel.High));
        _aap.Changed += v =>
        {
            if (_loading) return;
            TouchpadConfig.AapThreshold = (TouchpadConfig.AapLevel)v;
            ScheduleApply();
        };

        stack.Children.Add(Card("指针",
            Row("指针速度", null, speedPanel),
            Row("防误触", "手掌压到触控板时不响应", _aap)));

        // ---- 其他 ----
        _leaveOnMouse = new GlassToggle();
        _leaveOnMouse.Changed += on => { if (!_loading) { TouchpadConfig.LeaveOnWithMouse = on; ScheduleApply(); } };
        _edgy = new GlassToggle();
        _edgy.Changed += on => { if (!_loading) { TouchpadConfig.EnableEdgy = on; ScheduleApply(); } };

        stack.Children.Add(Card("其他",
            Row("连接鼠标时保持触控板开启", null, _leaveOnMouse),
            Row("屏幕边缘手势", null, _edgy)));

        scroll.Content = stack;
        return scroll;
    }

    private UIElement BuildFooter()
    {
        var border = new Border { Padding = new Thickness(22, 8, 18, 14) };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _footerText = new TextBlock
        {
            FontSize = 11.5,
            Foreground = SubBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 12, 0)
        };
        grid.Children.Add(_footerText);
        Grid.SetColumn(_footerText, 0);

        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(GhostButton("系统设置", OnOpenSettings));
        right.Children.Add(GhostButton("恢复默认", OnWindowsPreset, left: 8));
        grid.Children.Add(right);
        Grid.SetColumn(right, 1);

        border.Child = grid;
        return border;
    }

    // ============ 组件工厂 ============

    /// <summary>细滚动条（macOS 风），替掉 WPF 默认那条 17px 宽的灰疙瘩</summary>
    private static Style ThinScrollBarStyle()
    {
        const string xaml = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
              <Grid Background='Transparent'>
                <Track x:Name='PART_Track' IsDirectionReversed='True'>
                  <Track.Thumb>
                    <Thumb>
                      <Thumb.Template>
                        <ControlTemplate TargetType='Thumb'>
                          <Border Background='#66808A99' CornerRadius='3' Margin='2,0' />
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>";

        var template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        var style = new Style(typeof(ScrollBar));
        style.Setters.Add(new Setter(ScrollBar.WidthProperty, 9.0));
        style.Setters.Add(new Setter(ScrollBar.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(ScrollBar.TemplateProperty, template));
        return style;
    }

    private UIElement Card(string title, params UIElement[] rows)
    {
        var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        outer.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = InkBrush,
            Margin = new Thickness(6, 0, 0, 6)
        });

        var card = new Border
        {
            CornerRadius = new CornerRadius(CardRadius),
            Background = CardBrush,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1)
        };

        var stack = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Background = SepBrush,
                    Margin = new Thickness(14, 0, 14, 0)
                });
            }
            stack.Children.Add(rows[i]);
        }

        if (_liquid)
        {
            // 液态玻璃卡片：外层再套一圈左上亮的镜边，画出「水珠」厚度
            var wrapper = new Grid();
            wrapper.Children.Add(card);
            wrapper.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(CardRadius),
                IsHitTestVisible = false,
                BorderThickness = new Thickness(1.2),
                BorderBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF), 0.00),
                        new GradientStop(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF), 0.50),
                        new GradientStop(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF), 1.00)
                    }
                }
            });
            card.Child = stack;
            outer.Children.Add(wrapper);
        }
        else
        {
            card.Child = stack;
            outer.Children.Add(card);
        }
        return outer;
    }

    private UIElement Row(string label, string? hint, UIElement control)
    {
        var grid = new Grid { Margin = new Thickness(14, 8, 14, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            Foreground = InkBrush
        });
        if (hint != null)
        {
            text.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11,
                Foreground = SubBrush,
                Margin = new Thickness(0, 2, 12, 0)
            });
        }
        grid.Children.Add(text);
        Grid.SetColumn(text, 0);

        var wrap = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        wrap.Children.Add(control);
        grid.Children.Add(wrap);
        Grid.SetColumn(wrap, 1);

        return grid;
    }

    private UIElement GhostButton(string text, Action onClick, double left = 0)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(left, 0, 0, 0),
            Cursor = Cursors.Hand,
            Background = GhostBrush,
            Foreground = InkBrush,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1)
        };

        var template = new ControlTemplate(typeof(Button));
        var factory = new FrameworkElementFactory(typeof(Border));
        factory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
        { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
        { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness")
        { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        cp.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding("Padding")
        { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        factory.AppendChild(cp);
        template.VisualTree = factory;
        btn.Template = template;

        btn.Click += (_, _) => onClick();
        return btn;
    }

    // ============ 数据加载 ============

    private void LoadConfig()
    {
        _loading = true;
        try
        {
            _naturalTp.Set(TouchpadConfig.IsMacNaturalScroll);
            _pan.Set(TouchpadConfig.PanEnabled);
            _zoom.Set(TouchpadConfig.ZoomEnabled);
            _taps.Set(TouchpadConfig.TapsEnabled);
            _twoFingerTap.Set(TouchpadConfig.TwoFingerTapEnabled);
            _tapAndDrag.Set(TouchpadConfig.TapAndDrag);
            _rightZone.Set(TouchpadConfig.RightClickZoneEnabled);
            _leaveOnMouse.Set(TouchpadConfig.LeaveOnWithMouse);
            _edgy.Set(TouchpadConfig.EnableEdgy);

            _fourFinger.SelectValue(TouchpadConfig.FourFinger);
            _threeFinger.SelectValue(TouchpadConfig.ThreeFinger);
            _aap.SelectValue(TouchpadConfig.AapThreshold);

            _speed.SetValue(TouchpadConfig.CursorSpeed);
            _speedLabel.Text = TouchpadConfig.CursorSpeed.ToString();

            try { _naturalMouse.Set(MouseWheelConfig.IsNatural()); }
            catch { _naturalMouse.Set(false); }
        }
        finally { _loading = false; }
    }

    private void RefreshStatus()
    {
        var st = TouchpadConfig.GetStatus();

        // ⚠️ 不用 st.IsPrecisionTouchpad：本机实测该 HKLM 键不存在，但触控板一切正常，
        //    用它会误报「需要重启电脑」。真正的判据是 HKCU 下 PrecisionTouchPad 键已生成。
        bool ready = st.DriverInstalled && HasUserKey();

        if (ready)
        {
            _statusPillText.Text = "● 已就绪";
            _statusPillText.Foreground = GreenBrush;
            _statusPill.Background = Argb(0x26, 0x30, 0xD1, 0x58);
            _footerText.Text = "改动自动生效，触控板闪断一下属正常";
        }
        else if (st.DriverInstalled)
        {
            _statusPillText.Text = "● 需要重启电脑";
            _statusPillText.Foreground = OrangeBrush;
            _statusPill.Background = Argb(0x26, 0xFF, 0x9F, 0x0A);
            _footerText.Text = "驱动已装好，重启电脑后全部选项才生效";
        }
        else
        {
            _statusPillText.Text = "● 驱动未安装";
            _statusPillText.Foreground = RedBrush;
            _statusPill.Background = Argb(0x26, 0xFF, 0x45, 0x3A);
            _footerText.Text = "请先运行 Install.bat 安装驱动";
        }
    }

    private static bool HasUserKey()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(TouchpadConfig.UserKeyPath);
            return k != null;
        }
        catch { return false; }
    }

    // ============ 行为 ============

    private void ScheduleApply()
    {
        _applyTimer.Stop();
        _applyTimer.Start();
    }

    /// <summary>裸写注册表不会通知 PTP 引擎，必须重启触控板设备节点才生效</summary>
    private void ApplyNow()
    {
        var t = Task.Run(() => TouchpadConfig.RestartTouchpadDevice());
        t.ContinueWith(r => Dispatcher.Invoke(() =>
        {
            Toast(r.Result.Success ? "已生效" : "已保存，重启电脑后生效");
        }));
    }

    private void SetMouseNatural(bool on)
    {
        var r = MouseWheelConfig.SetNatural(on);
        if (r.NeedsAdmin)
        {
            _naturalMouse.Set(!on);
            Toast("改鼠标滚轮需要以管理员身份运行");
            return;
        }
        if (!r.Success)
        {
            _naturalMouse.Set(!on);
            Toast("鼠标设置写入失败");
            return;
        }
        Task.Run(() => MouseWheelConfig.RestartDevices())
            .ContinueWith(_ => Dispatcher.Invoke(() => Toast("鼠标滚轮方向已生效")));
    }

    private void ApplyPreset(int index)
    {
        if (_loading) return;
        string name = index switch
        {
            0 => "macOS 手势",
            1 => "Windows 默认",
            _ => "极简防误触"
        };
        switch (index)
        {
            case 0: TouchpadConfig.ApplyMacPreset(); break;
            case 1: TouchpadConfig.ApplyWindowsPreset(); break;
            default: TouchpadConfig.ApplyMinimalPreset(); break;
        }
        LoadConfig();
        Toast($"已套用「{name}」");
        ScheduleApply();
    }

    private void OnWindowsPreset() => ApplyPreset(1);

    private void OnOpenSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:devices-touchpad") { UseShellExecute = true });
        }
        catch
        {
            Toast("无法打开系统设置");
        }
    }

    private void Toast(string msg)
    {
        _toastText.Text = msg;
        _toast.BeginAnimation(OpacityProperty, null);
        _toast.BeginAnimation(OpacityProperty,
            new System.Windows.Media.Animation.DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(160))));

        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer!.Stop();
            _toast.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(
                1, 0, new Duration(TimeSpan.FromMilliseconds(320))));
        };
        _toastTimer.Start();
    }
}
