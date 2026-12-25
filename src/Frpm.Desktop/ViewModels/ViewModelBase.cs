using CommunityToolkit.Mvvm.ComponentModel;

namespace Frpm.Desktop.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    public virtual Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;
}
