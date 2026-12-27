using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartTeachWork.Services;

namespace SmartTeachWork.Settings;

public partial class SettingsView : UserControl
{
    private readonly WorkPlugin _owner;
    private bool _loading = true;

    public SettingsView(WorkPlugin owner)
    {
        _owner = owner;
        InitializeComponent();
        ApplyTheme(owner.HostIsDark);
        LoadValues();
    }

    private WorkSettings S => _owner.Settings;
    private WorkStore Store => _owner.Store;

    // ================= 主题 =================

    public void ApplyTheme(bool dark)
    {
        void Set(string key, string hex) =>
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        if (dark)
        {
            Set("StpCard", "#FF1B1D22");
            Set("StpCardBorder", "#FF2C2F36");
            Set("StpText", "#FFE9EDF5");
            Set("StpSub", "#FF9AA1AD");
            Set("StpAccent", "#FF4C8DFF");
            Set("StpTrack", "#FF33373F");
            Set("StpHover", "#FF262A31");
            Set("StpHeader", "#FF2E323A");
        }
        else
        {
            Set("StpCard", "#FFFFFFFF");
            Set("StpCardBorder", "#FFE4E6EB");
            Set("StpText", "#FF1B1D22");
            Set("StpSub", "#FF6E7480");
            Set("StpAccent", "#FF2F6BFF");
            Set("StpTrack", "#FFE9EBF0");
            Set("StpHover", "#FFF2F4F8");
            Set("StpHeader", "#FFE9EBF0");
        }
    }

    // ================= 读取 =================

    public void Refresh()
    {
        LoadValues();
    }

    private void LoadValues()
    {
        _loading = true;

        BoardSwitch.IsChecked = S.ShowBoard;
        TopmostSwitch.IsChecked = S.Topmost;
        LockSwitch.IsChecked = S.Locked;
        ThroughSwitch.IsChecked = S.ClickThrough;
        DoneSwitch.IsChecked = S.ShowDone;

        MarkChips(ViewToday, ViewTomorrow, ViewWeek, ViewAll, S.View);
        MarkChips(SortDue, SortSubject, null, null, S.Sort);
        MarkChips(ThemeAuto, ThemeDark, ThemeLight, null, S.Theme);

        FontSlider.Value = S.FontSize;
        OpacitySlider.Value = S.Opacity;
        WidthSlider.Value = S.BoardWidth;
        FontVal.Text = $"{S.FontSize:0} pt";
        OpacityVal.Text = $"{S.Opacity * 100:0}%";
        WidthVal.Text = $"{S.BoardWidth:0} px";

        BuildSubjectChips();

        var total = Store.Items.Count;
        var pending = Store.Items.Count(i => !i.Done);
        var today = Store.ForView("today", false, "due").Count(i => !i.Done);
        var overdue = Store.Items.Count(i => i.Overdue);

        DataText.Text = $"共 {total} 条 · 未完成 {pending} 条";
        if (total == 0)
        {
            StateTitle.Text = "还没有任何作业记录";
            StateHint.Text = "点右边「记一条作业」开始记，第一节课布置的就能立刻挂到桌面上。";
        }
        else if (today == 0 && overdue == 0)
        {
            StateTitle.Text = "今天的作业都做完了";
            StateHint.Text = pending > 0 ? $"还有 {pending} 条是往后几天交的，切到「本周」能看到。" : "看板上现在是空的。";
        }
        else
        {
            StateTitle.Text = $"今天还有 {today} 项没交" + (overdue > 0 ? $"，{overdue} 项已过期" : "");
            StateHint.Text = "看板上标黄的今天交，标红的已经过期。";
        }

        _loading = false;
    }

    private void MarkChips(Button a, Button? b, Button? c, Button? d, string value)
    {
        foreach (var btn in new[] { a, b, c, d })
        {
            if (btn is null) continue;
            var on = string.Equals(btn.Tag as string, value, StringComparison.Ordinal);
            btn.Style = (Style)FindResource(on ? "ChipOn" : "Chip");
        }
    }

    private void BuildSubjectChips()
    {
        SubjectPanel.Children.Clear();
        foreach (var sub in S.Subjects)
        {
            var btn = new Button
            {
                Content = sub + "  ✕",
                Style = (Style)FindResource("Chip"),
                Margin = new Thickness(0, 0, 8, 8),
                Tag = sub,
                ToolTip = "点一下从科目表里删掉"
            };
            btn.Click += (_, _) =>
            {
                if (S.Subjects.Count <= 1) return;
                S.Subjects.Remove(sub);
                _owner.SaveSettings();
                BuildSubjectChips();
            };
            SubjectPanel.Children.Add(btn);
        }
    }

    // ================= 看板 =================

    private void ShowBoard_Click(object sender, RoutedEventArgs e)
    {
        _owner.SetBoardVisible(true);
        LoadValues();
    }

    private void AddWork_Click(object sender, RoutedEventArgs e) => _owner.ShowAddDialog(null);

    private void BoardSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _owner.SetBoardVisible(BoardSwitch.IsChecked == true);
    }

    private void TopmostSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.Topmost = TopmostSwitch.IsChecked == true;
        _owner.SaveSettings();
        _owner.ApplyLook();
    }

    private void LockSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.Locked = LockSwitch.IsChecked == true;
        _owner.SaveSettings();
        _owner.ApplyLook();
    }

    private void ThroughSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.ClickThrough = ThroughSwitch.IsChecked == true;
        _owner.SaveSettings();
        _owner.ApplyLook();
    }

    private void DoneSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.ShowDone = DoneSwitch.IsChecked == true;
        _owner.SaveSettings();
        _owner.Rebuild();
    }

    private void View_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string v) return;
        S.View = v;
        _owner.SaveSettings();
        MarkChips(ViewToday, ViewTomorrow, ViewWeek, ViewAll, v);
        _owner.Rebuild();
    }

    private void Sort_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string v) return;
        S.Sort = v;
        _owner.SaveSettings();
        MarkChips(SortDue, SortSubject, null, null, v);
        _owner.Rebuild();
    }

    // ================= 外观 =================

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string v) return;
        S.Theme = v;
        _owner.SaveSettings();
        MarkChips(ThemeAuto, ThemeDark, ThemeLight, null, v);
        _owner.ApplyLook();
    }

    private void FontSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (FontVal is null) return;
        FontVal.Text = $"{e.NewValue:0} pt";
        if (_loading) return;
        S.FontSize = e.NewValue;
        _owner.SaveSettings();
        _owner.Rebuild();
    }

    private void OpacitySlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OpacityVal is null) return;
        OpacityVal.Text = $"{e.NewValue * 100:0}%";
        if (_loading) return;
        S.Opacity = e.NewValue;
        _owner.SaveSettings();
        _owner.ApplyLook();
    }

    private void WidthSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (WidthVal is null) return;
        WidthVal.Text = $"{e.NewValue:0} px";
        if (_loading) return;
        S.BoardWidth = e.NewValue;
        _owner.SaveSettings();
        _owner.ApplyLook();
    }

    // ================= 科目 / 数据 =================

    private void AddSubject_Click(object sender, RoutedEventArgs e)
    {
        var name = NewSubjectBox.Text.Trim();
        if (name.Length == 0) return;
        if (S.Subjects.Any(x => string.Equals(x, name, StringComparison.Ordinal))) { NewSubjectBox.Text = ""; return; }
        S.Subjects.Add(name);
        NewSubjectBox.Text = "";
        _owner.SaveSettings();
        BuildSubjectChips();
    }

    private void ClearDone_Click(object sender, RoutedEventArgs e)
    {
        var done = Store.Items.Count(i => i.Done);
        if (done == 0) { MessageBox.Show("没有已完成的作业。", "作业看板", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        if (MessageBox.Show($"删掉 {done} 条已完成的作业？", "作业看板", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        Store.Items.RemoveAll(i => i.Done);
        Store.Save();
        _owner.NotifyChanged();
        LoadValues();
    }

    private void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        var n = Store.Items.Count;
        if (n == 0) return;
        if (MessageBox.Show($"清空全部 {n} 条作业？清空后不能恢复。", "作业看板", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        Store.Items.Clear();
        Store.Save();
        _owner.NotifyChanged();
        LoadValues();
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Store.Save();
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{Store.FilePath}\"") { UseShellExecute = true });
        }
        catch { }
    }
}
