using System.Collections.ObjectModel;
using System.Windows;
using ExplorerBridge.Models;

namespace ExplorerBridge.Views;

public partial class DriveUsageWindow : Window
{
    private DriveUsageWindow(DriveUsageReport report, string actionText)
    {
        InitializeComponent();
        SummaryText = $"{report.Blockers.Count} app/process{(report.Blockers.Count == 1 ? string.Empty : "es")} may be using {report.DriveLetter} while trying to {actionText}.";
        WarningText = report.Warning;
        HasWarning = report.HasWarning;
        foreach (var blocker in report.Blockers)
        {
            Items.Add(new DriveUsageProcessSelection(blocker));
        }

        DataContext = this;
    }

    public ObservableCollection<DriveUsageProcessSelection> Items { get; } = [];

    public string SummaryText { get; }

    public string WarningText { get; }

    public bool HasWarning { get; }

    public DriveUsageDialogResult Result { get; private set; } =
        new(DriveUsageDecision.Cancel, []);

    public static DriveUsageDialogResult ShowDialog(
        Window? owner,
        DriveUsageReport report,
        string actionText)
    {
        var window = new DriveUsageWindow(report, actionText);
        if (owner is not null)
        {
            window.Owner = owner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        _ = window.ShowDialog();
        return window.Result;
    }

    private void CloseSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = Items
            .Where(item => item.IsSelected && item.CanRequestClose)
            .Select(item => item.Process)
            .ToList();
        if (selected.Count == 0)
        {
            System.Windows.MessageBox.Show(
                this,
                "Select at least one app that can be closed.",
                "ExplorerBridge",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        Result = new DriveUsageDialogResult(DriveUsageDecision.CloseSelected, selected);
        DialogResult = true;
        Close();
    }

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        Result = new DriveUsageDialogResult(DriveUsageDecision.Retry, []);
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Result = new DriveUsageDialogResult(DriveUsageDecision.Cancel, []);
        DialogResult = false;
        Close();
    }

    public sealed class DriveUsageProcessSelection
    {
        public DriveUsageProcessSelection(DriveUsageProcess process)
        {
            Process = process;
            IsSelected = process.CanRequestClose;
        }

        public DriveUsageProcess Process { get; }

        public bool IsSelected { get; set; }

        public bool CanRequestClose => Process.CanRequestClose;

        public string DisplayName => Process.DisplayName;

        public string SamplePathsDisplay => Process.SamplePathsDisplay;

        public string CloseStatus =>
            Process.CanRequestClose
                ? $"PID {Process.ProcessId} - {Process.HandleCount} handle{(Process.HandleCount == 1 ? string.Empty : "s")} found"
                : $"PID {Process.ProcessId} - close manually";
    }
}
