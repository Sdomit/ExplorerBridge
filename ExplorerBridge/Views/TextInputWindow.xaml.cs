using System.Windows;

namespace ExplorerBridge.Views;

public partial class TextInputWindow : Window
{
    public TextInputWindow(string title, string message, string initialValue)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ValueBox.Text = initialValue;
        ValueBox.SelectAll();
        ValueBox.Focus();
    }

    public string Value => ValueBox.Text;

    public static string? Prompt(Window owner, string title, string message, string initialValue)
    {
        var window = new TextInputWindow(title, message, initialValue)
        {
            Owner = owner
        };

        return window.ShowDialog() == true ? window.Value : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
