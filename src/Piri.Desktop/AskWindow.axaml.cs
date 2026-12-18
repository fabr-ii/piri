using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace Piri.Desktop;

public partial class AskWindow : Window
{
    public AskWindow()
    {
        AvaloniaXamlLoader.Load(this);
        Opened += (_, _) => { Activate(); this.FindControl<TextBox>("Input")?.Focus(); };
        Deactivated += (_, _) => Close(null);
    }

    private void Input_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var q = (sender as TextBox)?.Text?.Trim();
            Close(string.IsNullOrEmpty(q) ? null : q);
        }
        else if (e.Key == Key.Escape)
        {
            Close(null);
        }
    }
}
