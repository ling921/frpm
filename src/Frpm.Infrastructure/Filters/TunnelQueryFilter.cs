using Frpm.Domain.Entities;
using Ling.Filter;

namespace Frpm.Infrastructure.Filters;

[DefaultSort(nameof(Tunnel.IsPinned), Descending = true)]
[DefaultSort("ProviderAccount.DisplayName")]
[DefaultSort(nameof(Tunnel.Name))]
public sealed partial class TunnelQueryFilter : IFilterable<Tunnel>, ISortable<Tunnel>
{
    [NullCheckFilter(nameof(Tunnel.DeletedAt))]
    public bool? IsDeleted { get; set; } = false;

    public Guid? ProviderAccountId { get; set; }

    public bool? IsHidden { get; set; }

    [MultiFieldFilter(
        nameof(Tunnel.Name),
        nameof(Tunnel.RemoteAddress),
        nameof(Tunnel.NodeName),
        nameof(Tunnel.LocalAddress))]
    public string? Keyword { get; set; }
}
