using Avalonia;
using Avalonia.Controls;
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
        MaxHeight = 680;
        SizeToContent = SizeToContent.Height;
        MinWidth = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = DesktopShell.Icon();

        _body = new StackPanel { Spacing = 12 };

        var cancel = new Button { Content = "取消", Cursor = new Cursor(StandardCursorType.Hand), IsCancel = true };
        cancel.Classes.Add("secondary");
        cancel.Click += (_, _) => Close(false);

        var submit = new Button { Content = submitLabel, Cursor = new Cursor(StandardCursorType.Hand), IsDefault = true };
        submit.Classes.Add("primary");
        submit.Click += (_, _) => Close(true);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { cancel, submit }
        };

        var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(24) };
        var scroll = new ScrollViewer
        {
            Content = _body,
            MaxHeight = 520,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scroll, 0);
        Grid.SetRow(buttons, 1);
        grid.Children.Add(scroll);
        grid.Children.Add(buttons);
        Content = grid;
    }

    public void AddField(string label, Control input)
    {
        _body.Children.Add(new StackPanel
        {
            Spacing = 5,
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeight.Medium },
                input
            }
        });
    }

    public void AddControl(Control control) => _body.Children.Add(control);

    public static StackPanel Field(string label, Control input) => new()
    {
        Spacing = 6,
        Children = { new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, input }
    };
}
