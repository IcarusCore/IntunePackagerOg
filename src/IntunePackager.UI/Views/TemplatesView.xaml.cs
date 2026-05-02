using System.Windows;
using IntunePackager.UI.ViewModels;

namespace IntunePackager.UI.Views;

public partial class TemplatesView : System.Windows.Controls.UserControl
{
    public TemplatesView()
    {
        InitializeComponent();
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is TemplatesViewModel vm)
            await vm.LoadTemplatesCommand.ExecuteAsync(null);
    }
}
