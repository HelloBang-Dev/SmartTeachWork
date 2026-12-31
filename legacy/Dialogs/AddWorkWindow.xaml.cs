using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartTeachWork.Services;

namespace SmartTeachWork.Dialogs;

/// <summary>自绘的小录入窗：科目 chips + 内容 + 截止时间。</summary>
public partial class AddWorkWindow : Window
{
    private readonly WorkPlugin _owner;
    private readonly WorkItem _item;
    private readonly bool _isNew;
    private string _dueKind = "today";

    internal AddWorkWindow(WorkPlugin owner, WorkItem? existing)
    {
        _owner = owner;
        InitializeComponent();
        _isNew = existing is null;
        _item = existing ?? new WorkItem { Subject = owner.Settings.Subjects.FirstOrDefault() ?? "语文" };

        ApplyLook();
        TitleText.Text = _isNew ? "记一条作业" : "编辑作业";
        OkBtn.Content = _isNew ? "保存" : "保存修改";
        ContentBox.Text = _item.Content;
        StarBox.IsChecked = _item.Priority > 0;

        BuildSubjects();
        BuildDueChips();
        Loaded += (_, _) => { ContentBox.Focus(); ContentBox.CaretIndex = ContentBox.Text.Length; };
    }

    private void ApplyLook()
    {
        var s = _owner.Settings;
        var dark = s.Theme == "dark" || (s.Theme == "auto" && (_owner.HostIsDark || SystemDark()));
        string bg, border, text, sub, accent, hover;
        if (dark) { bg = "#FF1B1D22"; border = "#FF31353D"; text = "#FFE9EDF5"; sub = "#FF9AA1AD"; accent = "#FF4C8DFF"; hover = "#FF272B33"; }
        else { bg = "#FFFFFFFF"; border = "#FFE2E5EB"; text = "#FF1B1D22"; sub = "#FF6E7480"; accent = "#FF2F6BFF"; hover = "#FFF1F3F7"; }

        Resources["DlgBg"] = new SolidColorBrush(C(bg));
        Resources["DlgBorder"] = new SolidColorBrush(C(border));
        Resources["DlgText"] = new SolidColorBrush(C(text));
        Resources["DlgSub"] = new SolidColorBrush(C(sub));
        Resources["DlgAccent"] = new SolidColorBrush(C(accent));
        Resources["DlgHover"] = new SolidColorBrush(C(hover));
    }

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static bool SystemDark()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    private void BuildSubjects()
    {
        SubjectPanel.Children.Clear();
        foreach (var sub in _owner.Settings.Subjects)
        {
            var rb = new RadioButton
            {
                Content = sub,
                GroupName = "subject",
                Style = (Style)FindResource("Chip"),
                IsChecked = string.Equals(sub, _item.Subject, StringComparison.Ordinal)
            };
            rb.Checked += (_, _) => _item.Subject = sub;
            SubjectPanel.Children.Add(rb);
        }
    }

    private void BuildDueChips()
    {
        var existing = WorkItem.Parse(_item.Due);
        _dueKind = existing is null ? "none"
            : existing.Value.Date == DateTime.Today ? "today"
            : existing.Value.Date == DateTime.Today.AddDays(1) ? "tomorrow"
            : existing.Value.Date == DateTime.Today.AddDays(2) ? "after"
            : "custom";

        var opts = new (string key, string label)[]
        {
            ("none", "不设期限"), ("today", "今天交"), ("tomorrow", "明天交"), ("after", "后天交"), ("custom", "自定义")
        };
        DuePanel.Children.Clear();
        foreach (var (key, label) in opts)
        {
            var rb = new RadioButton
            {
                Content = label,
                GroupName = "due",
                Style = (Style)FindResource("Chip"),
                IsChecked = _dueKind == key
            };
            rb.Checked += (_, _) => { _dueKind = key; DueBox.Visibility = key == "custom" ? Visibility.Visible : Visibility.Collapsed; };
            DuePanel.Children.Add(rb);
        }

        DueBox.Text = existing?.ToString("yyyy-MM-dd") ?? DateTime.Today.AddDays(3).ToString("yyyy-MM-dd");
        DueBox.Visibility = _dueKind == "custom" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var content = ContentBox.Text.Trim();
        if (content.Length == 0)
        {
            MessageBox.Show("写点内容再保存吧。", "作业看板", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _item.Content = content;
        _item.Priority = StarBox.IsChecked == true ? 1 : 0;
        _item.Due = _dueKind switch
        {
            "none" => "",
            "today" => DateTime.Today.ToString("yyyy-MM-dd"),
            "tomorrow" => DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"),
            "after" => DateTime.Today.AddDays(2).ToString("yyyy-MM-dd"),
            _ => WorkItem.Parse(DueBox.Text.Trim())?.ToString("yyyy-MM-dd") ?? DateTime.Today.ToString("yyyy-MM-dd")
        };
        if (_isNew) _item.Assigned = DateTime.Today.ToString("yyyy-MM-dd");

        _owner.CommitItem(_item, _isNew);
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }
}
