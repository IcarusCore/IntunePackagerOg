using System.IO;
using IntunePackager.UI.ViewModels;
using DragEventArgs = System.Windows.DragEventArgs;
using DragDropEffects = System.Windows.DragDropEffects;
using DataFormats = System.Windows.DataFormats;

namespace IntunePackager.UI.Views;

public partial class PackageWizardView : System.Windows.Controls.UserControl
{
    public PackageWizardView()
    {
        InitializeComponent();
    }

    private void DropZone_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void DropZone_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not PackageWizardViewModel vm) return;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var paths = (string[])e.Data.GetData(DataFormats.FileDrop)!;
        if (paths.Length == 0) return;

        var first = paths[0];
        if (Directory.Exists(first))
            vm.OnFolderDropped(first);
        else if (File.Exists(first))
            vm.OnFileDropped(first);
    }
}
