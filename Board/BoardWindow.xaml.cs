using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using SmartTeachWork.Services;

namespace SmartTeachWork.Board;

/// <summary>桌面上的那块“作业看板”。</summary>
public partial class BoardWindow : Window
{
    private readonly WorkPlugin _owner;
    private bool _draggingWidth;
    private double _startX, _startWidth;

    internal BoardWindow(WorkPlugin owner)
    {
        _owner = owner;
        InitializeComponent();
        ApplyLook();
        PlaceOnScreen();
        Rebuild();

        SourceInitialized += (_, _) => ApplyClickThrough();
        Closed += (_, _) => { };
    }

    private WorkSettings S => _owner.Settings;
    private WorkStore Store => _owner.Store;

    // ================= 外观 =================

    internal void ApplyLook()
    {
        Width = S.BoardWidth;
        Opacity = S.Opacity;
        Topmost = S.Topmost;

        var dark = S.Theme == "dark" || (S.Theme == "auto" && (_owner.HostIsDark || IsSystemDark()));
        var d = new ResourceDictionary();
        void Set(string k, string hex) => d[k] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        if (dark)
        {
            Set("BoardBg", "#F21B1D22");
            Set("BoardBorder", "#FF31353D");
            Set("BoardText", "#FFE9EDF5");
            Set("BoardSub", "#FF9AA1AD");
            Set("BoardHover", "#FF272B33");
            Set("BoardAccent", "#FF4C8DFF");
        }
        else
        {
            Set("BoardBg", "#F7FFFFFF");
            Set("BoardBorder", "#FFE2E5EB");
            Set("BoardText", "#FF1B1D22");
            Set("BoardSub", "#FF6E7480");
            Set("BoardHover", "#FFF1F3F7");
            Set("BoardAccent", "#FF2F6BFF");
        }
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(d);

        Grip.Visibility = S.Locked ? Visibility.Collapsed : Visibility.Visible;
        ApplyClickThrough();
        Rebuild();
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    internal void ApplyClickThrough()
    {
        try
        {
            var h = new WindowInteropHelper(this).Handle;
            Native.SetClickThrough(h, S.ClickThrough);
        }
        catch { }
    }

    internal void PlaceOnScreen()
    {
        // 用 WPF 的 DIP 工作区（SystemParameters 直接是 DIP），不要拿 Win32 的物理像素算，否则高缩放下会跑到屏幕外
        var wa = SystemParameters.WorkArea;
        var left = S.PosLeft >= 0 ? S.PosLeft : wa.Right - S.BoardWidth - 120;
        var top = S.PosTop >= 0 ? S.PosTop : wa.Top + 96;
        Left = Math.Clamp(left, wa.Left, Math.Max(wa.Left, wa.Right - 240));
        Top = Math.Clamp(top, wa.Top, Math.Max(wa.Top, wa.Bottom - 200));
    }

    internal void SavePosition()
    {
        S.PosLeft = Left;
        S.PosTop = Top;
        S.BoardWidth = Width;
        _owner.SaveSettings();
    }

    // ================= 列表 =================

    internal void Rebuild()
    {
        var view = S.View;
        var label = view switch
        {
            "tomorrow" => "明天要交的",
            "week" => "本周（含未完成）",
            "all" => "全部作业",
            _ => "今天"
        };
        var wd = "日一二三四五六"[(int)DateTime.Today.DayOfWeek];
        SubTitle.Text = $"{DateTime.Today.Month}月{DateTime.Today.Day}日 周{wd} · {label}";
        SubTitle.Text += S.Locked ? " · 已锁定" : "";
        if (S.ClickThrough) SubTitle.Text += " · 穿透中";

        var list = Store.ForView(view, S.ShowDone, S.Sort);
        ItemsPanel.Children.Clear();

        if (list.Count == 0)
        {
            ItemsPanel.Children.Add(new TextBlock
            {
                Text = "这一栏没有作业，点右上角 ＋ 记一条。",
                FontSize = S.FontSize - 2,
                Foreground = (Brush)FindResource("BoardSub"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 6, 4, 6)
            });
        }
        else
        {
            foreach (var item in list)
                ItemsPanel.Children.Add(BuildRow(item));
        }

        var pending = list.Count(i => !i.Done);
        PendingText.Text = pending.ToString();
        PendingBadge.Visibility = pending == 0 ? Visibility.Collapsed : Visibility.Visible;
        FootText.Text = list.Count == 0
            ? "点击圆圈打勾，右键更多"
            : $"共 {list.Count} 项 · 未完成 {pending} 项 · 右键更多";
    }

    private FrameworkElement BuildRow(WorkItem item)
    {
        var row = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 5, 8, 5),
            Margin = new Thickness(0, 0, 0, 4),
            Background = Brushes.Transparent
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // 打勾圆圈
        var circle = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1.6),
            BorderBrush = (Brush)FindResource(item.Done ? "BoardAccent" : "BoardSub"),
            Background = item.Done ? (Brush)FindResource("BoardAccent") : Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(2, 3, 8, 0),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = "✓",
                FontSize = 10,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = item.Done ? Visibility.Visible : Visibility.Collapsed
            }
        };
        circle.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            _owner.Store.SetDone(item, !item.Done);
            _owner.NotifyChanged();
        };
        Grid.SetColumn(circle, 0);
        grid.Children.Add(circle);

        // 科目 + 内容
        var text = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(SubjectColor(item.Subject, 0.16)),
            Child = new TextBlock
            {
                Text = item.Subject,
                FontSize = S.FontSize - 3,
                Foreground = new SolidColorBrush(SubjectColor(item.Subject, 1)),
                FontWeight = FontWeights.SemiBold
            }
        });

        if (!string.IsNullOrEmpty(item.DueLabel))
        {
            var dueBrush = item.Overdue ? "#FFE5484D" : item.DueToday ? "#FFE0A100" : "#FF9AA1AD";
            head.Children.Add(new TextBlock
            {
                Text = item.DueLabel,
                FontSize = S.FontSize - 3,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dueBrush)),
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        if (item.Priority > 0)
            head.Children.Add(new TextBlock
            {
                Text = " ★",
                FontSize = S.FontSize - 3,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFF8A00")),
                VerticalAlignment = VerticalAlignment.Center
            });
        text.Children.Add(head);

        text.Children.Add(new TextBlock
        {
            Text = item.Content,
            FontSize = S.FontSize,
            Foreground = (Brush)FindResource(item.Done ? "BoardSub" : "BoardText"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
            TextDecorations = item.Done ? TextDecorations.Strikethrough : null
        });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        row.Child = grid;

        // 悬停高亮
        row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("BoardHover");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;

        // 右键菜单
        var menu = new ContextMenu();
        var miDone = new MenuItem { Header = item.Done ? "标为未完成" : "标为已完成" };
        miDone.Click += (_, _) => { _owner.Store.SetDone(item, !item.Done); _owner.NotifyChanged(); };
        menu.Items.Add(miDone);

        var miEdit = new MenuItem { Header = "编辑这条…" };
        miEdit.Click += (_, _) => _owner.EditItem(item);
        menu.Items.Add(miEdit);

        var miStar = new MenuItem { Header = item.Priority > 0 ? "取消重点" : "标为重点" };
        miStar.Click += (_, _) => { item.Priority = item.Priority > 0 ? 0 : 1; _owner.Store.Save(); _owner.NotifyChanged(); };
        menu.Items.Add(miStar);

        menu.Items.Add(new Separator());
        var miDel = new MenuItem { Header = "删除" };
        miDel.Click += (_, _) =>
        {
            var ok = MessageBox.Show($"删除“{item.Subject} · {item.Content}”？", "作业看板",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
            if (!ok) return;
            _owner.Store.Remove(item);
            _owner.NotifyChanged();
        };
        menu.Items.Add(miDel);

        row.ContextMenu = menu;
        return row;
    }

    internal static Color SubjectColor(string subject, double alpha)
    {
        // 一组稳当的科目色，按名字定死，换电脑也不变
        var map = new Dictionary<string, string>
        {
            ["语文"] = "#E5484D", ["数学"] = "#2F6BFF", ["英语"] = "#8B5CF6",
            ["物理"] = "#00A6A6", ["化学"] = "#2FBF71", ["生物"] = "#4CAF50",
            ["政治"] = "#E0A100", ["历史"] = "#B26A2A", ["地理"] = "#0EA5E9",
            ["体育"] = "#16A34A", ["音乐"] = "#EC4899", ["美术"] = "#F97316",
            ["信息"] = "#0EA5E9", ["其他"] = "#6E7480"
        };
        var hex = map.TryGetValue(subject, out var h) ? h : "#5B8DEF";
        var c = (Color)ColorConverter.ConvertFromString(hex);
        return Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B);
    }

    // ================= 交互 =================

    private void Head_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (S.Locked || S.ClickThrough) return;
        try { DragMove(); } catch { }
        SavePosition();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => _owner.ShowAddDialog(null);
    private void Hide_Click(object sender, RoutedEventArgs e) => _owner.SetBoardVisible(false);

    private void CycleView_Click(object sender, RoutedEventArgs e)
    {
        S.View = S.View switch
        {
            "today" => "tomorrow",
            "tomorrow" => "week",
            "week" => "all",
            _ => "today"
        };
        _owner.SaveSettings();
        Rebuild();
    }

    private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (S.Locked) return;
        _draggingWidth = true;
        _startX = PointToScreen(e.GetPosition(this)).X;
        _startWidth = Width;
        Grip.CaptureMouse();
        Grip.MouseMove += Grip_MouseMove;
        Grip.MouseLeftButtonUp += Grip_MouseUp;
    }

    private void Grip_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_draggingWidth) return;
        var dx = PointToScreen(e.GetPosition(this)).X - _startX;
        Width = Math.Clamp(_startWidth + dx, 300, 620);
    }

    private void Grip_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _draggingWidth = false;
        Grip.ReleaseMouseCapture();
        Grip.MouseMove -= Grip_MouseMove;
        Grip.MouseLeftButtonUp -= Grip_MouseUp;
        SavePosition();
    }
}
