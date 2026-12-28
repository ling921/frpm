using System.Linq.Expressions;
using Frpm.Abstractions.Models;
using Ling.Filter;

namespace Frpm.Desktop.Filters;

public sealed partial class ProviderNodeFilter : IFilterable<ProviderNodeModel>
{
    public bool? IsOnline { get; set; }

    [MultiFieldFilter(
        nameof(ProviderNodeModel.Name),
        nameof(ProviderNodeModel.Description),
        nameof(ProviderNodeModel.Address),
        nameof(ProviderNodeModel.Region),
        nameof(ProviderNodeModel.AllowedTypes),
        CaseInsensitive = true)]
    public string? Keyword { get; set; }

    [FilterIgnore]
    public bool OnlyLowLoad { get; set; }

    [CustomFilter]
    private Expression<Func<ProviderNodeModel, bool>>? FilterLowLoad()
    {
        return OnlyLowLoad ? n => n.LoadPercent == null || n.LoadPercent <= 50 : null;
    }
}
