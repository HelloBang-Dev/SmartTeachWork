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
/// SmartTeachWork（黑板贴）：按 ZongziTEK 黑板贴的思路做——桌面上贴一块小黑板，
/// 上面是日期/星期/周次、当前或下一节课、倒计时，下面是能随手写的作业与提醒。
/// 黑板贴不是看板：它是"贴"在桌面上的，可拖、可置顶、双击就能写字。
/// </summary>
public sealed class WorkPlugin : IStpPlugin, IStpSettingsPlugin, IStpCapsulePlugin
{
    private IStpHost? _host;
    private BoardWindow? _board;
    private BoardData _data = new();

    public void OnLoad(IStpHost host)
    {
        _host = host;
        Load();
        // 调试用：STW_AUTOPEN=1 启动时直接把黑板贴贴出来
        if (Environment.GetEnvironmentVariable("STW_AUTOPEN") == "1") ToggleBoard();
    }

    public void OnUnload()
    {
        _board?.Close();
        _board = null;
    }

    public IEnumerable<StpCapsuleItem> GetCapsuleItems()
    {
        yield return new StpCapsuleItem("stw", "\uE70B", "黑板贴", ToggleBoard);
    }

    public IEnumerable<StpSettingsPage> GetSettingsPages()
    {
        yield return new StpSettingsPage("stw", "SmartTeachWork", "\uE70B", BuildSettings);
    }

    private void ToggleBoard()
    {
        if (_board is not null && _board.IsVisible)
        {
            _board.Close();
            _board = null;
            return;
        }

        _board = new BoardWindow(_data);
        _board.PositionChanged += (x, y) =>
        {
            _data.X = x;
            _data.Y = y;
            Save();
        };
        _board.TextChanged += text =>
        {
            _data.Text = text;
            Save();
        };
        _board.Closed += (_, _) => _board = null;
        _board.Show();
    }

    private void Load()
    {
        try
        {
            var path = DataPath();
            if (File.Exists(path))
                _data = JsonSerializer.Deserialize<BoardData>(File.ReadAllText(path)) ?? new BoardData();
        }
        catch { _data = new BoardData(); }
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

    private string DataPath() => Path.Combine(_host?.DataDirectory ?? AppContext.BaseDirectory, "board.json");

    // ---------------- 设置页 ----------------

    private Control BuildSettings()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = "黑板贴", FontSize = 20, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(new TextBlock { Text = "贴在桌面上的小黑板，写作业和提醒用。", FontSize = 12, Foreground = Brushes.Gray });

        panel.Children.Add(Row("打开黑板贴", "点一下贴到桌面，再点一下收回", "打开", ToggleBoard));
        panel.Children.Add(Row("显示日期与周次", "顶部那行日期和「第 N 周」", null, null, _data.ShowDate, v => { _data.ShowDate = v; Save(); _board?.Apply(_data); }));
        panel.Children.Add(Row("显示课程与倒计时", "当前/下一节课和距离下课的时间", null, null, _data.ShowLesson, v => { _data.ShowLesson = v; Save(); _board?.Apply(_data); }));
        panel.Children.Add(Row("字号", "黑板贴里所有文字一起缩放", null, null, false, null, slider: true));
        panel.Children.Add(Row("重置位置", "回到屏幕右上角", "重置", () =>
        {
            _data.X = -1;
            _data.Y = -1;
            Save();
            _board?.Apply(_data);
        }));

        return new Border { Padding = new Thickness(4), Child = panel };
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
            var s = new Slider { Minimum = 0.8, Maximum = 1.6, Value = _data.Scale, Width = 160, VerticalAlignment = VerticalAlignment.Center };
            s.PropertyChanged += (_, e) =>
            {
                if (e.Property != Slider.ValueProperty) return;
                _data.Scale = s.Value;
                Save();
                _board?.Apply(_data);
            };
            right = s;
        }

        if (right is not null)
        {
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
        }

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

/// <summary>黑板贴上要记住的东西。</summary>
public sealed class BoardData
{
    public string Text { get; set; } = "今天作业：\n1. 数学 练习册 P32\n2. 语文 背课文\n3. 英语 单词 20 个";
    public double X { get; set; } = -1;
    public double Y { get; set; } = -1;
    public double Opacity { get; set; } = 0.94;
    public double Scale { get; set; } = 1.0;
    public bool ShowDate { get; set; } = true;
    public bool ShowLesson { get; set; } = true;
    public bool Topmost { get; set; } = true;
}

/// <summary>黑板贴本体：深绿黑板底 + 白色粉笔字，贴着桌面，能拖能写。</summary>
public sealed class BoardWindow : Window
{
    private readonly BoardData _data;
    private readonly TextBlock _dateLine = new();
    private readonly TextBlock _lessonLine = new();
    private readonly TextBlock _countLine = new();
    private readonly TextBox _note = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private PixelPoint _press;
    private Point _from;
    private bool _dragging;

    public event Action<int, int>? PositionChanged;
    public event Action<string>? TextChanged;

    public BoardWindow(BoardData data)
    {
        _data = data;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        Topmost = data.Topmost;
        ShowInTaskbar = false;
        CanResize = false;
        Width = 420 * data.Scale;
        SizeToContent = SizeToContent.Height;

        Resources = new ResourceDictionary
        {
            ["TextControlBackground"] = Brushes.Transparent,
            ["TextControlBackgroundPointerOver"] = Brushes.Transparent,
            ["TextControlBackgroundFocused"] = Brushes.Transparent,
            ["TextControlBorderBrush"] = Brushes.Transparent,
            ["TextControlBorderBrushPointerOver"] = Brushes.Transparent,
            ["TextControlBorderBrushFocused"] = Brushes.Transparent
        };
        Content = Build();
        Opened += (_, _) =>
        {
            RestorePosition();
            Apply(data);
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
            Tick();
        };
        Closed += (_, _) => _timer.Stop();
    }

    private Control Build()
    {
        var chalk = new SolidColorBrush(Color.Parse("#E9F1EC"));

        _dateLine.FontSize = 12.5;
        _dateLine.Foreground = chalk;
        _dateLine.Opacity = 0.82;

        _lessonLine.FontSize = 15;
        _lessonLine.FontWeight = FontWeight.SemiBold;
        _lessonLine.Foreground = chalk;

        _countLine.FontSize = 34;
        _countLine.FontWeight = FontWeight.Bold;
        _countLine.Foreground = chalk;
        _countLine.Margin = new Thickness(0, 2, 0, 0);

        _note.FontSize = 13;
        _note.Foreground = chalk;
        _note.Background = Brushes.Transparent;
        _note.BorderThickness = new Thickness(0);
        _note.AcceptsReturn = true;
        _note.TextWrapping = TextWrapping.Wrap;
        _note.MinHeight = 120;
        _note.Text = _data.Text;
        _note.TextChanged += (_, _) => TextChanged?.Invoke(_note.Text ?? "");

        var header = new StackPanel { Spacing = 1, Children = { _dateLine, _lessonLine, _countLine } };

        var body = new Border
        {
            // 黑板漆面：中间偏亮一点，四角发暗，像真黑板被灯照到
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.15, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.85, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#1F3B33"), 0),
                    new GradientStop(Color.Parse("#16261F"), 0.55),
                    new GradientStop(Color.Parse("#101A16"), 1)
                }
            },
            BorderBrush = new SolidColorBrush(Color.Parse("#3A5A4C")),
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(18, 12, 18, 14),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetX = 0, OffsetY = 8, Blur = 26, Color = Color.Parse("#66000000") }),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    header,
                    new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#33FFFFFF")) },
                    _note
                }
            }
        };

        var root = new Border { Padding = new Thickness(6), Child = body };
        root.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            _press = Position;
            _from = e.GetPosition(this);
            _dragging = true;
            e.Pointer.Capture(root);
        };
        root.PointerMoved += (_, e) =>
        {
            if (!_dragging) return;
            var p = e.GetPosition(this);
            var s = RenderScaling <= 0 ? 1 : RenderScaling;
            var dx = (p.X - _from.X) * s;
            var dy = (p.Y - _from.Y) * s;
            if (Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;
            Position = new PixelPoint((int)(_press.X + dx), (int)(_press.Y + dy));
        };
        root.PointerReleased += (_, e) =>
        {
            if (!_dragging) return;
            _dragging = false;
            e.Pointer.Capture(null);
            PositionChanged?.Invoke(Position.X, Position.Y);
        };

        // 右键：置顶 / 更透明 / 关闭
        var menu = new ContextMenu();
        var top = new MenuItem { Header = "置顶" };
        top.Click += (_, _) =>
        {
            _data.Topmost = !_data.Topmost;
            Topmost = _data.Topmost;
        };
        var ghost = new MenuItem { Header = "更透一点" };
        ghost.Click += (_, _) =>
        {
            _data.Opacity = Math.Max(0.55, _data.Opacity - 0.1);
            Opacity = _data.Opacity;
        };
        var close = new MenuItem { Header = "收起来" };
        close.Click += (_, _) => Close();
        menu.Items.Add(top);
        menu.Items.Add(ghost);
        menu.Items.Add(close);
        root.ContextMenu = menu;

        return root;
    }

    public void Apply(BoardData data)
    {
        _dateLine.IsVisible = data.ShowDate;
        _lessonLine.IsVisible = data.ShowLesson;
        _countLine.IsVisible = data.ShowLesson;
        Opacity = data.Opacity;
        Topmost = data.Topmost;
        Width = 420 * data.Scale;
        var s = data.Scale;
        _dateLine.FontSize = 12.5 * s;
        _lessonLine.FontSize = 15 * s;
        _countLine.FontSize = 34 * s;
        _note.FontSize = 13 * s;
        if (!_dragging) RestorePosition();
        Tick();
    }

    private void RestorePosition()
    {
        var screen = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null) return;
        var wa = screen.WorkingArea;
        var width = (int)(Width * (RenderScaling <= 0 ? 1 : RenderScaling));
        if (_data.X < 0 || _data.Y < 0)
        {
            Position = new PixelPoint(wa.X + wa.Width - width - 40, wa.Y + 70);
            return;
        }
        var x = Math.Clamp((int)_data.X, wa.X + 12, Math.Max(wa.X + 12, wa.X + wa.Width - width - 12));
        var y = Math.Clamp((int)_data.Y, wa.Y + 12, Math.Max(wa.Y + 12, wa.Y + wa.Height - 160));
        Position = new PixelPoint(x, y);
    }

    private void Tick()
    {
        var now = DateTime.Now;
        var first = new DateTime(now.Year, 1, 1);
        var week = (int)Math.Ceiling(((now - first).TotalDays + first.DayOfWeek.GetHashCode() + 1) / 7);
        var weekNames = new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
        _dateLine.Text = $"{now:M 月 d 日} {weekNames[(int)now.DayOfWeek]} · 第 {week} 周";

        var (name, start, end) = NextLesson(now);
        _lessonLine.Text = name;
        if (!TimeSpan.TryParse(end, out var endTime))
        {
            _countLine.Text = now.ToString("HH:mm");
            return;
        }

        var left = endTime - now.TimeOfDay;
        if (left.TotalSeconds <= 0)
        {
            _countLine.Text = now.ToString("HH:mm");
            return;
        }
        var t = TimeSpan.FromSeconds(Math.Max(0, left.TotalSeconds));
        _countLine.Text = t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>按 island.json 的课表算当前/下一节，没有课表就显示时间。</summary>
    private static (string Name, string Start, string End) NextLesson(DateTime now)
    {
        try
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SmartTeachPen", "data", "island.json");
            if (!File.Exists(path)) return ("暂无课表", "", "");

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (!root.TryGetProperty("Periods", out var periods)) return ("暂无课表", "", "");

            string? firstName = null;
            foreach (var p in periods.EnumerateArray())
            {
                var name = p.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
                var start = p.TryGetProperty("Start", out var s) ? s.GetString() ?? "" : "";
                var end = p.TryGetProperty("End", out var e) ? e.GetString() ?? "" : "";
                if (!TimeSpan.TryParse(start, out var st) || !TimeSpan.TryParse(end, out var et)) continue;
                firstName ??= name;
                if (now.TimeOfDay < et && now.TimeOfDay >= st) return (name, start, end);
                if (now.TimeOfDay < st) return ($"下一节 {name}", start, end);
            }
            return ("今天课上完了", "", "");
            // 没有课表就不编，直接说没有
        }
        catch
        {
            return ("暂无课表", "", "");
        }
    }
}
