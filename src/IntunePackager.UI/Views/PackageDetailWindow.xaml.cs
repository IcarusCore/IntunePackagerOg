using System.Windows;

namespace IntunePackager.UI.Views;

public partial class PackageDetailWindow : System.Windows.Window
{
    public PackageDetailWindow() => InitializeComponent();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
