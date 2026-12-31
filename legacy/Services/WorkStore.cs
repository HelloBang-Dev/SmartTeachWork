using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartTeachWork.Services;

/// <summary>一条作业。</summary>
public sealed class WorkItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Subject { get; set; } = "语文";
    public string Content { get; set; } = "";
    /// <summary>布置日期 yyyy-MM-dd。</summary>
    public string Assigned { get; set; } = Today();
    /// <summary>截止日期 yyyy-MM-dd；空 = 没期限。</summary>
    public string Due { get; set; } = "";
    public bool Done { get; set; }
    /// <summary>0 普通，1 重点。</summary>
    public int Priority { get; set; }

    public static string Today() => DateTime.Now.ToString("yyyy-MM-dd");

    public DateTime? DueDate => Parse(Due);
    public DateTime AssignedDate => Parse(Assigned) ?? DateTime.Today;

    public static DateTime? Parse(string? s)
        => DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>过期了（截止日早于今天，且没做完）。</summary>
    public bool Overdue => !Done && DueDate is DateTime d && d.Date < DateTime.Today;

    /// <summary>今天截止。</summary>
    public bool DueToday => !Done && DueDate is DateTime d && d.Date == DateTime.Today;

    public string DueLabel => DueDate is DateTime d
        ? d.Date == DateTime.Today ? "今天交"
        : d.Date == DateTime.Today.AddDays(1) ? "明天交"
        : d.Date < DateTime.Today ? $"已过期 {d:MM-dd}"
        : $"{d:MM-dd} 交"
        : "";
}

public sealed class WorkSettings
{
    // 看板
    public bool ShowBoard { get; set; } = true;
    public bool Topmost { get; set; } = true;
    public bool Locked { get; set; } = false;
    public bool ClickThrough { get; set; } = false;
    public bool ShowDone { get; set; } = false;
    /// <summary>today / tomorrow / week / all</summary>
    public string View { get; set; } = "today";
    /// <summary>due / subject</summary>
    public string Sort { get; set; } = "due";

    // 外观
    /// <summary>auto / dark / light</summary>
    public string Theme { get; set; } = "auto";
    public double FontSize { get; set; } = 14;
    public double Opacity { get; set; } = 0.94;
    public double BoardWidth { get; set; } = 380;
    public double PosLeft { get; set; } = -1;
    public double PosTop { get; set; } = -1;

    // 科目
    public List<string> Subjects { get; set; } = new()
    {
        "语文", "数学", "英语", "物理", "化学", "生物", "政治", "历史", "地理", "其他"
    };

    [JsonIgnore] public string FilePath { get; private set; } = "";

    public static WorkSettings Load(string dataDir)
    {
        var path = Path.Combine(dataDir, "settings.json");
        WorkSettings s;
        try
        {
            s = File.Exists(path)
                ? JsonSerializer.Deserialize<WorkSettings>(File.ReadAllText(path)) ?? new WorkSettings()
                : new WorkSettings();
        }
        catch { s = new WorkSettings(); }
        s.FilePath = path;
        s.Clamp();
        return s;
    }

    public void Save()
    {
        try
        {
            Clamp();
            if (string.IsNullOrWhiteSpace(FilePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void Clamp()
    {
        FontSize = Math.Clamp(FontSize, 11, 24);
        Opacity = Math.Clamp(Opacity, 0.55, 1);
        BoardWidth = Math.Clamp(BoardWidth, 300, 620);
        if (View != "today" && View != "tomorrow" && View != "week" && View != "all") View = "today";
        if (Sort != "due" && Sort != "subject") Sort = "due";
        if (Theme != "auto" && Theme != "dark" && Theme != "light") Theme = "auto";
        if (Subjects is null || Subjects.Count == 0) Subjects = new List<string> { "语文", "数学", "英语", "其他" };
        Subjects = Subjects.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToList();
    }
}

/// <summary>作业数据 + 存取。</summary>
public sealed class WorkStore
{
    private readonly string _path;
    public List<WorkItem> Items { get; private set; } = new();

    public WorkStore(string dataDir)
    {
        _path = Path.Combine(dataDir, "works.json");
        Load();
    }

    public string FilePath => _path;

    public void Load()
    {
        try
        {
            if (!File.Exists(_path)) { Items = new(); return; }
            Items = JsonSerializer.Deserialize<List<WorkItem>>(File.ReadAllText(_path)) ?? new();
            Items.RemoveAll(i => string.IsNullOrWhiteSpace(i.Content) && string.IsNullOrWhiteSpace(i.Subject));
        }
        catch { Items = new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(Items, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void Add(WorkItem item)
    {
        Items.Add(item);
        Save();
    }

    public void Remove(WorkItem item)
    {
        Items.RemoveAll(i => i.Id == item.Id);
        Save();
    }

    public void SetDone(WorkItem item, bool done)
    {
        item.Done = done;
        Save();
    }

    /// <summary>按看板视图挑出要显示的作业。</summary>
    public List<WorkItem> ForView(string view, bool showDone, string sort)
    {
        var today = DateTime.Today;
        IEnumerable<WorkItem> q = Items;

        q = view switch
        {
            "tomorrow" => q.Where(i => i.AssignedDate.Date <= today.AddDays(1) &&
                                      (!i.DueDate.HasValue || i.DueDate.Value.Date >= today.AddDays(1))),
            "week" => q.Where(i => i.AssignedDate.Date >= today.AddDays(-6) &&
                                   (!i.DueDate.HasValue || i.DueDate.Value.Date >= today)),
            "all" => q,
            _ => q.Where(i => i.AssignedDate.Date == today || !i.Done)
        };

        if (!showDone) q = q.Where(i => !i.Done);

        return sort switch
        {
            "subject" => q.OrderBy(i => i.Done).ThenBy(i => i.Subject).ThenBy(i => i.DueDate ?? DateTime.MaxValue).ToList(),
            _ => q.OrderBy(i => i.Done)
                  .ThenBy(i => i.DueDate ?? DateTime.MaxValue)
                  .ThenBy(i => i.Subject)
                  .ToList()
        };
    }

    public int PendingCount(string view)
        => ForView(view, false, "due").Count(i => !i.Done);
}
