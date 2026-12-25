using Frpm.Abstractions.Models;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.Helpers;

internal static class FormatHelpers
{
    public static string FormatBytes(long? bytes)
    {
        if (bytes is null || bytes < 0) return "—";
        if (bytes == 0) return "0 B";
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = Math.Min((int)Math.Floor(Math.Log(bytes.Value, 1024)), units.Length - 1);
        var val = bytes.Value / Math.Pow(1024, i);
        return val >= 100 ? $"{val:F0} {units[i]}" : val >= 10 ? $"{val:F1} {units[i]}" : $"{val:F2} {units[i]}";
    }

    public static string FormatBandwidth(long? bytesPerSecond)
    {
        if (bytesPerSecond is null or <= 0) return "—";
        var mbps = (bytesPerSecond.Value * 8.0) / 1_000_000.0;
        if (mbps >= 1) return mbps >= 100 ? $"{mbps:F0} Mbps" : $"{mbps:F1} Mbps";
        return $"{bytesPerSecond.Value * 8.0 / 1_000.0:F0} Kbps";
    }

    public static string FormatRelativeTime(DateTimeOffset? time)
    {
        if (time is null) return "从未";
        var diff = DateTimeOffset.UtcNow - time.Value;
        if (diff.TotalSeconds < 10) return "刚刚";
        if (diff.TotalSeconds < 60) return $"{(int)diff.TotalSeconds} 秒前";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes} 分钟前";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours} 小时前";
        if (diff.TotalDays < 30) return $"{(int)diff.TotalDays} 天前";
        return time.Value.ToLocalTime().ToString("yyyy-MM-dd");
    }

    public static string FormatUptime(long seconds)
    {
        if (seconds <= 0) return "0 分钟";
        var ts = TimeSpan.FromSeconds(seconds);
        if (ts.Days > 0) return $"{ts.Days} 天 {ts.Hours} 小时";
        if (ts.Hours > 0) return $"{ts.Hours} 小时 {ts.Minutes} 分钟";
        return $"{Math.Max(1, ts.Minutes)} 分钟";
    }

    public static string ProviderLabel(ProviderType type) => type switch
    {
        ProviderType.SakuraFrp => "SakuraFrp",
        ProviderType.LoliaFrp => "LoliaFrp",
        ProviderType.MeFrp => "ME Frp",
        _ => type.ToString()
    };

    public static string RuntimeLabel(TunnelRuntimeState state) => state switch
    {
        TunnelRuntimeState.Running => "运行中",
        TunnelRuntimeState.Starting => "启动中",
        TunnelRuntimeState.Stopping => "停止中",
        TunnelRuntimeState.Failed => "启动失败",
        _ => "已停止"
    };

    public static IReadOnlyList<string> PublicAddresses(TunnelModel tunnel)
    {
        var raw = !string.IsNullOrWhiteSpace(tunnel.RemoteAddress)
            ? tunnel.RemoteAddress.Trim()
            : tunnel.ProviderDomain?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(raw))
        {
            if (raw.All(char.IsDigit) && !string.IsNullOrWhiteSpace(tunnel.NodeAddress))
                return [$"{tunnel.NodeAddress.Trim()}:{raw}"];

            var parts = raw.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length > 0) return parts;
        }
        if (!string.IsNullOrWhiteSpace(tunnel.NodeAddress)) return [tunnel.NodeAddress.Trim()];
        return [];
    }

    public static string PublicAddress(TunnelModel tunnel)
    {
        var list = PublicAddresses(tunnel);
        return list.Count > 0 ? string.Join(", ", list) : "—";
    }

    public static string LocalEndpoint(TunnelModel tunnel)
    {
        if (string.IsNullOrWhiteSpace(tunnel.LocalAddress) && tunnel.LocalPort is null) return "—";
        if (!string.IsNullOrWhiteSpace(tunnel.LocalAddress) && tunnel.LocalPort is not null)
            return $"{tunnel.LocalAddress}:{tunnel.LocalPort}";
        return tunnel.LocalAddress ?? tunnel.LocalPort?.ToString() ?? "—";
    }
}
