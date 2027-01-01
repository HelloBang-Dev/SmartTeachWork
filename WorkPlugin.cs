using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SmartTeachPen.Sdk;

namespace SmartTeachWork;

/// <summary>
/// SmartTeachWork：自习课上摊在桌面最底层的作业看板。
/// 对标 Sticky-attention：一屏五颜六色的便利贴，每科一张，直接点着写作业；
/// 上课/自习时可以全屏占满展示，学生不用切窗口就能看作业。
/// </summary>
public sealed class WorkPlugin : IStpPlugin, IStpSettingsPlugin, IStpCapsulePlugin
{
    private IStpHost? _host;
    private WorkBoardWindow? _win;
    private WorkData _data = new();

    public void OnLoad(IStpHost host)
    {
        _host = host;
        Load();
        if (Environment.GetEnvironmentVariable("STW_AUTOPEN") == "1") Open();
    }

    public void OnUnload()
    {
        _win?.Close();
        _win = null;
    }

    public IEnumerable<StpCapsuleItem> GetCapsuleItems()
    {
        yield return new StpCapsuleItem("stw", "\uE70B", "作业看板", Toggle);
    }

    public IEnumerable<StpSettingsPage> GetSettingsPages()
    {
        yield return new StpSettingsPage("stw", "SmartTeachWork", "\uE70B", BuildSettings);
    }

    private void Toggle()
    {
        if (_win is not null && _win.IsVisible) { _win.Close(); _win = null; return; }
        Open();
    }

    private void Open()
    {
        _win = new WorkBoardWindow(_data);
        _win.Saved += Save;
        _win.Closed += (_, _) => _win = null;
        _win.Show();
    }

    private void Load()
    {
        try
        {
            var p = DataPath();
            if (File.Exists(p)) _data = JsonSerializer.Deserialize<WorkData>(File.ReadAllText(p)) ?? new WorkData();
        }
        catch { _data = new WorkData(); }
        if (_data.Items.Count == 0) _data = new WorkData();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(_host!.DataDirectory);
            File.WriteAllText(DataPath(), JsonSerializer.Serialize(_data,
                new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
        catch { }
    }

    private string DataPath() => Path.Combine(_host?.DataDirectory ?? AppContext.BaseDirectory, "work.json");

    // ---------------- 设置页 ----------------

    private Control BuildSettings()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = "作业看板", FontSize = 20, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(new TextBlock
        {
            Text = "自习课摊在桌面最底层的作业板，一科一张便利贴。",
            FontSize = 12,
            Foreground = Brushes.Gray
        });

        panel.Children.Add(Row("打开作业看板", "点一下铺到桌面底层，再点一下收起", "打开", Toggle));
        panel.Children.Add(Row("全屏展示", "自习课时铺满整屏，只管看不管手", "全屏", () => _win?.EnterShowMode()));
        panel.Children.Add(Row("显示日期与周次", "看板顶部那行", null, null, _data.ShowHeader,
            v => { _data.ShowHeader = v; Commit(); }));
        panel.Children.Add(Row("显示倒计时", "距下课还剩多久", null, null, _data.ShowCountdown,
            v => { _data.ShowCountdown = v; Commit(); }));
        panel.Children.Add(Row("字号", "所有便利贴一起缩放", null, null, false, null, slider: true));
        panel.Children.Add(Row("回到默认科目", "数学 / 语文 / 英语 / 物理 / 化学 / 其他", "重置", () =>
        {
            _data.Items = WorkData.DefaultItems();
            Commit();
        }));

        return new Border { Padding = new Thickness(4), Child = panel };
    }

    private void Commit()
    {
        Save();
        _win?.Apply(_data);
    }

    private Control Row(string title, string desc, string? button, Action? onClick,
        bool? toggle = null, Action<bool>? onToggle = null, bool slider = false)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var left = new StackPanel { Spacing = 1 };
        left.Children.Add(new TextBlock { Text = title, FontSize = 13 });
        left.Children.Add(new TextBlock { Text = desc, FontSize = 11, Foreground = Brushes.Gray });
        grid.Children.Add(left);

        Control? right = null;
        if (button is not null && onClick is not null)
        {
            var b = new Button { Content = button, FontSize = 12 };
            b.Click += (_, _) => onClick();
            right = b;
        }
        else if (toggle is bool t && onToggle is not null)
        {
            var sw = new ToggleSwitch { IsChecked = t, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
            sw.IsCheckedChanged += (_, _) => onToggle(sw.IsChecked == true);
            right = sw;
        }
        else if (slider)
        {
            var s = new Slider { Minimum = 0.7, Maximum = 1.6, Value = _data.Scale, Width = 160, VerticalAlignment = VerticalAlignment.Center };
            s.PropertyChanged += (_, e) =>
            {
                if (e.Property != Slider.ValueProperty) return;
                _data.Scale = s.Value;
                Commit();
            };
            right = s;
        }

        if (right is not null) { Grid.SetColumn(right, 1); grid.Children.Add(right); }

        return new Border
        {
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#22808080")),
            Padding = new Thickness(12, 8),
            Child = grid
        };
    }
}

/// <summary>看板数据：每科一张便利贴。</summary>
public sealed class WorkData
{
    public List<WorkItem> Items { get; set; } = DefaultItems();
    public double Scale { get; set; } = 1.0;
    public bool ShowHeader { get; set; } = true;
    public bool ShowCountdown { get; set; } = true;
    public bool ShowMode { get; set; }

    public static List<WorkItem> DefaultItems() => new()
    {
        new() { Subject = "数学", Text = "练习册 P32\n错题本整理", Color = "#FFF7B2" },
        new() { Subject = "语文", Text = "背《岳阳楼记》\n摘抄两段", Color = "#FFD9C4" },
        new() { Subject = "英语", Text = "单词 20 个\n听力 1 篇", Color = "#C9E7FF" },
        new() { Subject = "物理", Text = "实验报告", Color = "#D8F0D0" },
        new() { Subject = "化学", Text = "方程式 10 个", Color = "#E6DAFF" },
        new() { Subject = "其他", Text = "明天带尺规", Color = "#FFE3F0" }
    };
}

public sealed class WorkItem
{
    public string Subject { get; set; } = "科目";
    public string Text { get; set; } = "";
    public string Color { get; set; } = "#FFF7B2";
}

/// <summary>
/// 作业看板本体：铺满工作区、压在桌面最底层（不抢焦点、不进任务栏、无标题栏）。
/// 右上角一条半透明操作条：全屏展示 / 字号 / 收回；点便利贴直接改字。
/// </summary>
public sealed class WorkBoardWindow : Window
{
    private readonly WorkData _data;
    private readonly WrapPanel _wrap = new();
    private readonly TextBlock _header = new();
    private readonly TextBlock _count = new();
    private readonly StackPanel _toolbar;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _bottom = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _showMode;

    public event Action? Saved;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    private static readonly IntPtr HwndBottom = new(1);
    private const uint SwpNoMove = 0x0002, SwpNoSize = 0x0001, SwpNoActivate = 0x0010;

    public WorkBoardWindow(WorkData data)
    {
        _data = data;
        Title = "SmartTeachWork";
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        CanResize = false;
        Topmost = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };

        _toolbar = BuildToolbar();

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children =
            {
                BuildHeader(),
                Body(),
                Footer()
            }
        };
        Grid.SetRow(_toolbar, 0);
        Opened += (_, _) =>
        {
            FitToScreen();
            Apply(_data);
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
            Tick();
            SendToBottom();
            _bottom.Tick += (_, _) => SendToBottom();
            _bottom.Start();
        };
        Closed += (_, _) => { _timer.Stop(); _bottom.Stop(); };
    }

    private Control BuildHeader()
    {
        _header.FontSize = 15;
        _header.FontWeight = FontWeight.SemiBold;
        _header.Foreground = new SolidColorBrush(Color.Parse("#FF2B3A34"));

        _count.FontSize = 26;
        _count.FontWeight = FontWeight.Bold;
        _count.Foreground = new SolidColorBrush(Color.Parse("#FFE0603A"));

        var left = new StackPanel { Spacing = 0, Children = { _header, _count } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(7, 0, 7, 0) };
        grid.Children.Add(left);
        Grid.SetColumn(_toolbar, 1);
        grid.Children.Add(_toolbar);
        return grid;
    }

    private Control Body()
    {
        _wrap.Orientation = Orientation.Horizontal;
        var scroll = new ScrollViewer
        {
            Content = _wrap,
            Padding = new Thickness(4, 8, 4, 0),
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scroll, 1);
        return scroll;
    }

    private Control Footer()
    {
        var t = new TextBlock
        {
            Text = "SmartTeachWork · 自习课作业看板",
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.Parse("#FF8A9994")),
            Margin = new Thickness(8, 2, 0, 6)
        };
        Grid.SetRow(t, 2);
        return t;
    }

    private StackPanel BuildToolbar()
    {
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.35
        };
        bar.Children.Add(ToolButton("全屏展示", "\uE740", () =>
        {
            if (_showMode) ExitShowMode(); else EnterShowMode();
        }));
        bar.Children.Add(ToolButton("字号 +", "\uE8AA", () => Zoom(0.1)));
        bar.Children.Add(ToolButton("字号 −", "\uE8A4", () => Zoom(-0.1)));
        bar.Children.Add(ToolButton("收回", "\uE711", Close));
        bar.PointerEntered += (_, _) => bar.Opacity = 1;
        bar.PointerExited += (_, _) => bar.Opacity = 0.35;
        return bar;
    }

    private Control ToolButton(string tip, string glyph, Action act)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 5),
            Background = new SolidColorBrush(Color.Parse("#66FFFFFF")),
            Child = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe Fluent Icons,Segoe MDL2 Assets"),
                FontSize = 15,
                Foreground = new SolidColorBrush(Color.Parse("#FF2B3A34"))
            }
        };
        ToolTip.SetTip(b, tip);
        b.Cursor = new Cursor(StandardCursorType.Hand);
        b.PointerPressed += (_, e) => { e.Handled = true; act(); };
        return b;
    }

    private void Zoom(double d)
    {
        _data.Scale = Math.Clamp(_data.Scale + d, 0.7, 1.6);
        Apply(_data);
        Saved?.Invoke();
    }

    public void EnterShowMode()
    {
        _showMode = true;
        _data.ShowMode = true;
        _toolbar.Opacity = 0.2;
        Apply(_data);
        SendToBottom();
        Saved?.Invoke();
    }

    public void ExitShowMode()
    {
        _showMode = false;
        _data.ShowMode = false;
        Apply(_data);
        Saved?.Invoke();
    }

    private void FitToScreen()
    {
        var scr = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (scr is null) return;
        var log = scr.Scaling <= 0 ? 1 : scr.Scaling;
        var wa = scr.WorkingArea;
        Width = wa.Width / log;
        Height = wa.Height / log;
        Position = new PixelPoint(wa.X, wa.Y);
    }

    /// <summary>压到 z-order 最底：桌面之上、其它窗口之下，谁点都不会抢到它前面。</summary>
    private void SendToBottom()
    {
        try
        {
            var h = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (h != IntPtr.Zero) SetWindowPos(h, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        }
        catch { }
    }

    public void Apply(WorkData data)
    {
        _header.IsVisible = data.ShowHeader;
        _count.IsVisible = data.ShowCountdown;
        _wrap.Children.Clear();
        var s = data.Scale;
        foreach (var item in data.Items)
            _wrap.Children.Add(Note(item, s));

        // 展示模式：贴纸大一号、间距大、工具栏缩到角上
        _wrap.ItemHeight = double.NaN;
        Tick();
    }

    private Control Note(WorkItem item, double s)
    {
        var head = new TextBlock
        {
            Text = item.Subject,
            FontSize = 21 * s,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.Parse("#CC2B2B22"))
        };
        var body = new TextBox
        {
            Text = item.Text,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 15.5 * s,
            MinHeight = (110 * s),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.Parse("#EE2B2B22"))
        };
        body.TextChanged += (_, _) =>
        {
            item.Text = body.Text ?? "";
            Saved?.Invoke();
        };
        Resources = new ResourceDictionary
        {
            ["TextControlBackground"] = Brushes.Transparent,
            ["TextControlBackgroundPointerOver"] = Brushes.Transparent,
            ["TextControlBackgroundFocused"] = Brushes.Transparent,
            ["TextControlBorderBrush"] = Brushes.Transparent
        };

        var inner = new StackPanel { Spacing = 4, Children = { head, body } };
        var note = new Border
        {
            Width = (300 * s),
            Margin = new Thickness(6 * s),
            Padding = new Thickness(14 * s, 11 * s, 14 * s, 12 * s),
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.Parse(item.Color)),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetX = 0, OffsetY = 3, Blur = 9, Color = Color.Parse("#33000000") }),
            // 便利贴歪一点才像贴上去的
            RenderTransform = new RotateTransform(((item.Subject.Length * 37) % 5) - 2, 0.5, 0.5),
            Child = inner
        };
        return note;
    }

    private void Tick()
    {
        var now = DateTime.Now;
        var weekNames = new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
        var first = new DateTime(now.Year, 1, 1);
        var week = (int)Math.Ceiling(((now - first).TotalDays + (int)first.DayOfWeek + 1) / 7);
        _header.Text = $"{now:M 月 d 日} {weekNames[(int)now.DayOfWeek]} · 第 {week} 周";

        var (name, end) = NextLesson(now);
        if (!TimeSpan.TryParse(end, out var endTime))
        {
            _count.Text = now.ToString("HH:mm");
            return;
        }
        var left = endTime - now.TimeOfDay;
        if (left.TotalSeconds <= 0) { _count.Text = now.ToString("HH:mm"); return; }
        var t = TimeSpan.FromSeconds(left.TotalSeconds);
        _count.Text = t.TotalHours >= 1 ? $"{name} {(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                                        : $"{name} {t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>按 island.json 的课表算当前课的结束时间，没有课表就只显示时间。</summary>
    private static (string Name, string End) NextLesson(DateTime now)
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SmartTeachPen", "data", "island.json");
            if (!File.Exists(path)) return ("", "");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("Periods", out var periods)) return ("", "");
            string? nextName = null;
            foreach (var p in periods.EnumerateArray())
            {
                var name = p.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
                var start = p.TryGetProperty("Start", out var s) ? s.GetString() ?? "" : "";
                var end = p.TryGetProperty("End", out var e) ? e.GetString() ?? "" : "";
                if (!TimeSpan.TryParse(start, out var st) || !TimeSpan.TryParse(end, out var et)) continue;
                if (now.TimeOfDay >= st && now.TimeOfDay < et) return ($"{name} 剩", end);
                if (now.TimeOfDay < st && nextName is null) nextName = $"{name} 还有";
            }
            return ("已下课", "");
        }
        catch { return ("", ""); }
    }
}

