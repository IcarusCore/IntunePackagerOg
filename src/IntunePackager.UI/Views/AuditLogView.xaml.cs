using System.Windows;
using IntunePackager.UI.ViewModels;

namespace IntunePackager.UI.Views;

public partial class AuditLogView : System.Windows.Controls.UserControl
{
    public AuditLogView()
    {
        InitializeComponent();
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is AuditLogViewModel vm)
            await vm.LoadCommand.ExecuteAsync(null);
    }
}
