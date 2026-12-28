using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;

namespace Frpm.Desktop.ViewModels;

public sealed class RunListItemViewModel(TunnelRunModel model)
{
    public TunnelRunModel Model { get; } = model;
    public Guid Id => Model.Id;
    public Guid TunnelId => Model.TunnelId;
    public string TunnelName => Model.TunnelName;
    public string VersionText => $"v{Model.CliVersion}";
    public string StartedText => Model.StartedAt.ToLocalTime().ToString("MM-dd HH:mm:ss");
    public string Summary => Model.Summary ?? "";
    public bool HasSummary => !string.IsNullOrWhiteSpace(Model.Summary);
    public bool IsLive => Model.EndedAt is null;
    public bool IsError => Model.ExitCode is not null and not 0;
    public string StatusText => IsLive ? "运行中" : IsError ? $"退出 {Model.ExitCode}" : "已结束";
    public IBrush StatusBrush => IsLive ? Brushes.ForestGreen : IsError ? Brushes.Crimson : Brushes.Gray;
}

public sealed record TunnelFilterOption(Guid? Id, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class RunsViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Func<string, Task> _copyText;
    private readonly Func<Guid, Task> _exportLog;
    private readonly Func<string, Task<bool>> _confirm;

    private readonly List<string> _rawLines = [];
    private long _cursor;
    private Guid? _loadedRunId;
    private bool _isPolling;

    [ObservableProperty] private TunnelFilterOption? _selectedTunnelFilter;
    [ObservableProperty] private RunListItemViewModel? _selectedRun;
    [ObservableProperty] private string _logFilter = "";
    [ObservableProperty] private bool _autoScroll = true;
    [ObservableProperty] private string _terminalHeader = "未选择运行记录";
    [ObservableProperty] private string _logText = "暂无日志输出";
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<TunnelFilterOption> TunnelFilters { get; } = [];
    public ObservableCollection<RunListItemViewModel> Runs { get; } = [];

    public RunsViewModel(
        IFrpmWorkspace workspace,
        Func<Func<Task>, string?, Task> runAction,
        Func<string, Task> copyText,
        Func<Guid, Task> exportLog,
        Func<string, Task<bool>> confirm)
    {
        _workspace = workspace;
        _runAction = runAction;
        _copyText = copyText;
        _exportLog = exportLog;
        _confirm = confirm;
    }

    partial void OnSelectedTunnelFilterChanged(TunnelFilterOption? value)
    {
        _ = LoadRunsOnlyAsync();
    }

    partial void OnSelectedRunChanged(RunListItemViewModel? value)
    {
        _rawLines.Clear();
        _cursor = 0;
        _loadedRunId = value?.Id;
        TerminalHeader = value is null
            ? "未选择运行记录"
            : $"{value.TunnelName} · {value.VersionText}{(value.Model.ProcessId is { } pid ? $" · PID {pid}" : "")}";
        LogText = value is null ? "暂无日志输出" : "正在加载日志...";
        if (value is not null) _ = PollSelectedLogAsync();
    }

    partial void OnLogFilterChanged(string value) => RebuildLogText();

    public void FocusTunnel(Guid tunnelId)
    {
        var match = TunnelFilters.FirstOrDefault(x => x.Id == tunnelId);
        if (match is not null) SelectedTunnelFilter = match;
    }

    public void FocusRun(Guid runId)
    {
        var match = Runs.FirstOrDefault(x => x.Id == runId);
        if (match is not null) SelectedRun = match;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var tunnels = await _workspace.GetTunnelsAsync(ct);
        var currentFilterId = SelectedTunnelFilter?.Id;

        TunnelFilters.Clear();
        TunnelFilters.Add(new TunnelFilterOption(null, "全部隧道"));
        foreach (var t in tunnels) TunnelFilters.Add(new TunnelFilterOption(t.Id, t.Name));
        SelectedTunnelFilter = TunnelFilters.FirstOrDefault(x => x.Id == currentFilterId) ?? TunnelFilters[0];

        await LoadRunsOnlyAsync(ct);
        await PollSelectedLogAsync(ct);
    }

    private async Task LoadRunsOnlyAsync(CancellationToken ct = default)
    {
        var prevRunId = SelectedRun?.Id;
        var runs = await _workspace.GetRunsAsync(SelectedTunnelFilter?.Id, ct);
        Runs.Clear();
        foreach (var r in runs) Runs.Add(new RunListItemViewModel(r));
        IsEmpty = Runs.Count == 0;

        if (Runs.Count == 0)
        {
            SelectedRun = null;
        }
        else if (prevRunId is { } id && Runs.FirstOrDefault(x => x.Id == id) is { } existing)
        {
            if (SelectedRun?.Id != existing.Id) SelectedRun = existing;
        }
        else
        {
            SelectedRun = Runs[0];
        }
    }

    public async Task PollSelectedLogAsync(CancellationToken ct = default)
    {
        if (SelectedRun is not { } run || _isPolling) return;
        _isPolling = true;
        var runId = run.Id;
        try
        {
            var tail = await _workspace.TailLogAsync(runId, _cursor, ct);
            if (_loadedRunId != runId) return;
            _cursor = tail.NextCursor;
            if (tail.Lines.Count > 0)
            {
                _rawLines.AddRange(tail.Lines);
                if (_rawLines.Count > 3000) _rawLines.RemoveRange(0, _rawLines.Count - 3000);
            }
            RebuildLogText();
        }
        catch
        {
            // ignore transient tail errors
        }
        finally
        {
            _isPolling = false;
        }
    }

    private void RebuildLogText()
    {
        if (_rawLines.Count == 0)
        {
            LogText = "暂无日志输出";
            return;
        }
        var q = LogFilter.Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _rawLines
            : _rawLines.Where(l => l.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        LogText = filtered.Count == 0 ? "没有匹配的日志行" : string.Join(Environment.NewLine, filtered);
    }

    [RelayCommand] private Task RefreshNowAsync() => RefreshAsync();
    [RelayCommand] private Task CopyLogAsync() => _copyText(LogText);
    [RelayCommand] private Task ExportLogAsync() => SelectedRun is null ? Task.CompletedTask : _exportLog(SelectedRun.Id);

    [RelayCommand]
    private async Task CleanupLogsAsync()
    {
        var tunnelFilter = SelectedTunnelFilter;
        var target = tunnelFilter?.Id is not null
            ? $"隧道「{tunnelFilter.Label}」"
            : "全部隧道";
        if (!await _confirm($"确定清理{target}已结束的历史日志文件吗？当前正在查看和运行中的日志将被保留。")) return;
        var excluded = SelectedRun is { } r ? new[] { r.Id } : Array.Empty<Guid>();
        await _runAction(async () =>
        {
            await _workspace.CleanupLogsAsync(excluded, tunnelFilter?.Id);
        }, "已清理历史日志文件");
    }
}
