using System.Windows;
using System.Windows.Media;
using ExplorerBridge.ViewModels;
using Forms = System.Windows.Forms;
using WpfKey = System.Windows.Input.Key;
using WpfKeyboard = System.Windows.Input.Keyboard;
using WpfModifierKeys = System.Windows.Input.ModifierKeys;

namespace ExplorerBridge.Views;

public partial class QuickPaletteWindow : Window
{
    public QuickPaletteWindow(QuickPaletteViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Deactivated += Window_Deactivated;
    }

    public QuickPaletteViewModel ViewModel { get; }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        PositionNearCursor();
        SearchBox.Focus();
        WpfKeyboard.Focus(SearchBox);
        Activate();
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == WpfKey.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == WpfKey.Down)
        {
            ViewModel.MoveSelection(1);
            ItemsList.ScrollIntoView(ViewModel.SelectedItem);
            e.Handled = true;
            return;
        }

        if (e.Key == WpfKey.Up)
        {
            ViewModel.MoveSelection(-1);
            ItemsList.ScrollIntoView(ViewModel.SelectedItem);
            e.Handled = true;
            return;
        }

        if (e.Key == WpfKey.Enter)
        {
            var openInNewWindow = WpfKeyboard.Modifiers.HasFlag(WpfModifierKeys.Shift);
            ViewModel.OpenSelected(openInNewWindow);
            e.Handled = true;
            return;
        }

        if (e.Key == WpfKey.C && WpfKeyboard.Modifiers.HasFlag(WpfModifierKeys.Control))
        {
            ViewModel.CopySelectedPath();
            e.Handled = true;
            return;
        }

        if (e.Key == WpfKey.E && WpfKeyboard.Modifiers.HasFlag(WpfModifierKeys.Control))
        {
            var force = WpfKeyboard.Modifiers.HasFlag(WpfModifierKeys.Shift);
            _ = ViewModel.EjectSelectedAsync(force);
            e.Handled = true;
        }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        Close();
    }

    private void PositionNearCursor()
    {
        UpdateLayout();

        var cursor = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(cursor);
        var dpi = VisualTreeHelper.GetDpi(this);
        var widthPx = ActualWidth * dpi.DpiScaleX;
        var heightPx = ActualHeight * dpi.DpiScaleY;
        var workArea = screen.WorkingArea;

        var leftPx = Math.Min(Math.Max(cursor.X, workArea.Left), workArea.Right - widthPx);
        var topPx = Math.Min(Math.Max(cursor.Y, workArea.Top), workArea.Bottom - heightPx);

        Left = leftPx / dpi.DpiScaleX;
        Top = topPx / dpi.DpiScaleY;
    }
}
