using Frpm.Domain.Entities;
using Ling.Filter;

namespace Frpm.Infrastructure.Filters;

[DefaultSort(nameof(TunnelRun.StartedAt), Descending = true)]
public sealed partial class TunnelRunQueryFilter : IFilterable<TunnelRun>, ISortable<TunnelRun>, IPagedFilter
{
    public Guid? TunnelId { get; set; }
}
