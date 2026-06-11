using System.Windows;
using ExplorerBridge.ViewModels;

namespace ExplorerBridge.Views;

public partial class ProjectWorkspacesWindow : Window
{
    public ProjectWorkspacesWindow(ProjectWorkspacesViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
