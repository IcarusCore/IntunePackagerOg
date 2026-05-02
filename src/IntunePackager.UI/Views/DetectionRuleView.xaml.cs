using System.Windows;
using IntunePackager.UI.ViewModels;

namespace IntunePackager.UI.Views;

public partial class DetectionRuleView : System.Windows.Controls.UserControl
{
    public DetectionRuleView()
    {
        InitializeComponent();
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is DetectionRuleViewModel vm)
            await vm.LoadPackagesCommand.ExecuteAsync(null);
    }
}
