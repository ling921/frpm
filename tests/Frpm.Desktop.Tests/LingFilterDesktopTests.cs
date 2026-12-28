using Frpm.Abstractions.Models;
using Frpm.Desktop.Filters;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.Tests;

public sealed class LingFilterDesktopTests
{
    [Fact]
    public void TunnelModelFilter_matches_status_hidden_provider_and_keyword_in_memory()
    {
        var acc1 = Guid.NewGuid();
        var acc2 = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var running = new TunnelModel(Guid.NewGuid(), acc1, "ME", ProviderType.MeFrp, "1", "Home-Web", null, "http", "1", "香港", "127.0.0.1", 8080, "csors.com", null, TunnelRemoteState.Active, TunnelDesiredState.Running, TunnelRuntimeState.Running, null, now, null, null);
        var failed = new TunnelModel(Guid.NewGuid(), acc1, "ME", ProviderType.MeFrp, "2", "Game-UDP", null, "udp", "2", "武汉", "127.0.0.1", 27015, "ip:21511", null, TunnelRemoteState.Active, TunnelDesiredState.Running, TunnelRuntimeState.Failed, "err", now, null, null);
        var hidden = new TunnelModel(Guid.NewGuid(), acc2, "Lolia", ProviderType.LoliaFrp, "3", "Hidden-SSH", null, "tcp", "3", "上海", "127.0.0.1", 22, "ip:2222", null, TunnelRemoteState.Inactive, TunnelDesiredState.Stopped, TunnelRuntimeState.Stopped, null, now, null, null, IsHidden: true);
        var all = new[] { running, failed, hidden };

        var runningFilter = new TunnelModelFilter { IsHidden = false, StatusFilter = "running" };
        Assert.Equal([running.Id], all.Where(runningFilter.IsMatch).Select(x => x.Id));

        var issueFilter = new TunnelModelFilter { IsHidden = false, StatusFilter = "issue", Keyword = "27015" };
        Assert.Equal([failed.Id], all.Where(issueFilter.IsMatch).Select(x => x.Id));

        var hiddenFilter = new TunnelModelFilter { IsHidden = true, StatusFilter = "hidden", ProviderAccountId = acc2 };
        Assert.Equal([hidden.Id], all.Where(hiddenFilter.IsMatch).Select(x => x.Id));
    }

    [Fact]
    public void ProviderNodeFilter_matches_online_low_load_and_case_insensitive_keyword()
    {
        var n1 = new ProviderNodeModel("1", "香港 CN2", "hk.example.com", true, "香港", "100M", "tcp,http", null, "低延迟节点", LoadPercent: 25, IsOnline: true);
        var n2 = new ProviderNodeModel("2", "香港 高负载", "hk2.example.com", true, "香港", "100M", "tcp", null, "繁忙", LoadPercent: 85, IsOnline: true);
        var n3 = new ProviderNodeModel("3", "离线节点", "off.example.com", false, "上海", "50M", "tcp", null, "维护中", LoadPercent: 10, IsOnline: false);
        var all = new[] { n1, n2, n3 };

        var filter = new ProviderNodeFilter { IsOnline = true, OnlyLowLoad = true, Keyword = "cn2" };
        Assert.Equal(["1"], all.Where(filter.IsMatch).Select(x => x.Id));
    }
}
