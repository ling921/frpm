using System.Linq.Expressions;
using Frpm.Abstractions.Models;
using Frpm.Domain.Enums;
using Ling.Filter;

namespace Frpm.Desktop.Filters;

public sealed partial class TunnelModelFilter : IFilterable<TunnelModel>
{
    public Guid? ProviderAccountId { get; set; }

    public bool? IsHidden { get; set; }

    [FilterIgnore]
    public string StatusFilter { get; set; } = "all";

    [FilterIgnore]
    public string? Keyword { get; set; }

    [CustomFilter]
    private Expression<Func<TunnelModel, bool>>? FilterStatus()
    {
        return StatusFilter switch
        {
            "running" => t => t.RuntimeState == TunnelRuntimeState.Running || t.RuntimeState == TunnelRuntimeState.Starting,
            "stopped" => t => t.RuntimeState != TunnelRuntimeState.Running
                && t.RuntimeState != TunnelRuntimeState.Starting
                && t.RuntimeState != TunnelRuntimeState.Failed,
            "issue" => t => t.RuntimeState == TunnelRuntimeState.Failed || t.RemoteState == TunnelRemoteState.RemoteMissing,
            _ => null
        };
    }

    [CustomFilter]
    private Expression<Func<TunnelModel, bool>>? FilterKeyword()
    {
        var q = Keyword?.Trim();
        if (string.IsNullOrEmpty(q))
        {
            return null;
        }

        return t => t.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (t.RemoteAddress != null && t.RemoteAddress.Contains(q, StringComparison.OrdinalIgnoreCase))
            || (t.NodeName != null && t.NodeName.Contains(q, StringComparison.OrdinalIgnoreCase))
            || (t.LocalAddress != null && t.LocalAddress.Contains(q, StringComparison.OrdinalIgnoreCase))
            || (t.LocalPort != null && t.LocalPort.Value.ToString().Contains(q, StringComparison.OrdinalIgnoreCase));
    }
}
