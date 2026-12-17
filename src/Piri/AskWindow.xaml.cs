using System;
using System.Windows;
using System.Windows.Input;

namespace Piri;

public partial class AskWindow : Window
{
    public string? Question { get; private set; }

    private bool _closing;

    public AskWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => { Activate(); Input.Focus(); };
        Deactivated += (_, _) => Finish(false);
    }

    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Question = Input.Text.Trim();
            Finish(Question.Length > 0);
        }
        else if (e.Key == Key.Escape)
        {
            Finish(false);
        }
    }

    private void Finish(bool ok)
    {
        if (_closing) return;
        _closing = true;
        DialogResult = ok;
    }
}
