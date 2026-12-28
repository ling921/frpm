using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Frpm.Desktop;

internal sealed class FormDialog : Window
{
    private readonly StackPanel _body;

    public FormDialog(string title, string submitLabel = "保存")
    {
        Title = title;
        Width = 560;
        MaxHeight = 700;
        SizeToContent = SizeToContent.Height;
        MinWidth = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = DesktopShell.Icon();
        this[!BackgroundProperty] = this.GetResourceObservable("FrpmCanvasBrush").ToBinding();

        _body = new StackPanel { Spacing = 14 };

        var cancel = new Button { Content = "取消", Cursor = new Cursor(StandardCursorType.Hand), IsCancel = true };
        cancel.Classes.Add("secondary");
        cancel.Click += (_, _) => Close(false);

        var submit = new Button { Content = submitLabel, Cursor = new Cursor(StandardCursorType.Hand), IsDefault = true };
        submit.Classes.Add("primary");
        submit.Click += (_, _) => Close(true);

        var footer = new Border
        {
            Padding = new Thickness(24, 14),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 8,
                Children = { cancel, submit }
            }
        };
        footer[!Border.BackgroundProperty] = this.GetResourceObservable("FrpmSurfaceBrush").ToBinding();
        footer[!Border.BorderBrushProperty] = this.GetResourceObservable("FrpmBorderBrush").ToBinding();

        var scroll = new ScrollViewer
        {
            Content = new Border
            {
                Padding = new Thickness(24, 20, 20, 20),
                Child = _body
            },
            MaxHeight = 560,
            AllowAutoHide = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        Grid.SetRow(scroll, 0);
        Grid.SetRow(footer, 1);
        grid.Children.Add(scroll);
        grid.Children.Add(footer);
        Content = grid;
    }

    public void AddField(string label, Control input)
    {
        var labelText = new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeight.Medium };
        labelText[!TextBlock.ForegroundProperty] = this.GetResourceObservable("FrpmSecondaryInkBrush").ToBinding();
        _body.Children.Add(new StackPanel
        {
            Spacing = 6,
            Children = { labelText, input }
        });
    }

    public void AddControl(Control control) => _body.Children.Add(control);

    public static StackPanel Field(string label, Control input) => new()
    {
        Spacing = 5,
        Children =
        {
            new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeight.Medium, Classes = { "muted" } },
            input
        }
    };
}
