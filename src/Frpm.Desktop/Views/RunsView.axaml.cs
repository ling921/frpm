using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Frpm.Desktop.ViewModels;

namespace Frpm.Desktop.Views;

public partial class RunsView : UserControl
{
    private RunsViewModel? _vm;

    public RunsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null) _vm.PropertyChanged -= OnViewModelPropertyChanged;
        _vm = DataContext as RunsViewModel;
        if (_vm is not null) _vm.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RunsViewModel.LogText) && _vm is { AutoScroll: true })
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (LogOutputBox is not null)
                {
                    LogOutputBox.CaretIndex = LogOutputBox.Text?.Length ?? 0;
                }
            }, DispatcherPriority.Background);
        }
    }
}
