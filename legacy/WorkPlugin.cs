using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using SmartTeachPen.Plugins;
using SmartTeachWork.Board;
using SmartTeachWork.Dialogs;
using SmartTeachWork.Services;
using SmartTeachWork.Settings;

namespace SmartTeachWork;

/// <summary>SmartTeachWork · 作业看板（STP 原生插件）。</summary>
public sealed class WorkPlugin : IStpPlugin, IStpSettingsPlugin, IStpUiPlugin
{
    private IStpHost? _host;
    private BoardWindow? _board;
    private SettingsView? _view;

    public string Name => "SmartTeachWork";
    public string Title => "作业看板";

    internal WorkSettings Settings { get; private set; } = new();
    internal WorkStore Store { get; private set; } = null!;
    internal bool HostIsDark => _host?.IsDark ?? false;

    // ================= 生命周期 =================

    public void OnLoad(IStpHost host)
    {
        _host = host;
        try { Directory.CreateDirectory(host.DataDirectory); } catch { }

        Settings = WorkSettings.Load(host.DataDirectory);
        Store = new WorkStore(host.DataDirectory);

        try
        {
            File.WriteAllText(Path.Combine(host.DataDirectory, "loaded.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} 已加载 v1.0.0 · {Store.Items.Count} 条作业\r\n");
        }
        catch { }

        host.RunOnUi(() =>
        {
            if (Settings.ShowBoard) EnsureBoard();
        });
    }

    public void OnUnload()
    {
        try { _board?.Close(); } catch { }
        _board = null;
        _view = null;
    }

    // ================= 看板 =================

    private void EnsureBoard()
    {
        if (_board is not null)
        {
            if (!_board.IsVisible) _board.Show();
            _board.ApplyLook();
            return;
        }

        _board = new BoardWindow(this);
        _board.Show();
    }

    internal void SetBoardVisible(bool visible)
    {
        Settings.ShowBoard = visible;
        Settings.Save();

        _host?.RunOnUi(() =>
        {
            if (visible)
            {
                EnsureBoard();
            }
            else
            {
                try { _board?.Hide(); } catch { }
            }
        });
    }

    internal void ApplyLook()
    {
        _host?.RunOnUi(() =>
        {
            try { _board?.ApplyLook(); } catch { }
        });
    }

    internal void Rebuild()
    {
        _host?.RunOnUi(() =>
        {
            try { _board?.Rebuild(); } catch { }
            try { _view?.Refresh(); } catch { }
        });
    }

    internal void SaveSettings()
    {
        Settings.Save();
        try { _view?.Refresh(); } catch { }
    }

    internal void NotifyChanged()
    {
        Store.Save();
        Rebuild();
    }

    // ================= 录入 / 编辑 =================

    internal void ShowAddDialog(WorkItem? existing)
    {
        _host?.RunOnUi(() =>
        {
            var dlg = new AddWorkWindow(this, existing)
            {
                Owner = _board is { IsVisible: true } ? _board : null
            };
            try { dlg.ShowDialog(); } catch { dlg.Show(); }
        });
    }

    internal void EditItem(WorkItem item) => ShowAddDialog(item);

    internal void CommitItem(WorkItem item, bool isNew)
    {
        if (isNew) Store.Add(item);
        else Store.Save();
        NotifyChanged();
    }

    // ================= 宿主界面 =================

    public IReadOnlyList<IStpSettingsPage> SettingsPages => new List<IStpSettingsPage> { new WorkSettingsPage(this) };

    public FrameworkElement CreateView()
    {
        _view = new SettingsView(this);
        return _view;
    }

    private sealed class WorkSettingsPage : IStpSettingsPage
    {
        private readonly WorkPlugin _owner;
        public WorkSettingsPage(WorkPlugin owner) => _owner = owner;
        public string Title => "作业看板";
        public string Icon => "\uE7C3"; // 剪贴板
        public FrameworkElement CreateView() => _owner.CreateView();
    }
}
