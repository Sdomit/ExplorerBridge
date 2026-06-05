using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ExplorerBridge.Views;

public partial class ToastWindow : Window
{
    private readonly DispatcherTimer _timer = new()
    {
        Interval = TimeSpan.FromSeconds(2.8)
    };

    public ToastWindow(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Close();
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        PositionBottomRight();
        _timer.Start();
    }

    private void PositionBottomRight()
    {
        UpdateLayout();

        var cursor = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(cursor);
        var dpi = VisualTreeHelper.GetDpi(this);
        var workArea = screen.WorkingArea;
        const int margin = 18;

        Left = (workArea.Right - (ActualWidth * dpi.DpiScaleX) - margin) / dpi.DpiScaleX;
        Top = (workArea.Bottom - (ActualHeight * dpi.DpiScaleY) - margin) / dpi.DpiScaleY;
    }
}
