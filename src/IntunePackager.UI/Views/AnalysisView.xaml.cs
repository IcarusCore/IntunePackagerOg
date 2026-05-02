using System.IO;
using IntunePackager.UI.ViewModels;
using DragEventArgs = System.Windows.DragEventArgs;
using DragDropEffects = System.Windows.DragDropEffects;
using DataFormats = System.Windows.DataFormats;

namespace IntunePackager.UI.Views;

public partial class AnalysisView : System.Windows.Controls.UserControl
{
    public AnalysisView()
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

    private async void DropZone_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not AnalysisViewModel vm) return;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var paths = (string[])e.Data.GetData(DataFormats.FileDrop)!;
        var first = paths.FirstOrDefault(p => File.Exists(p));
        if (first != null)
            await vm.AnalyzeFileAsync(first);
    }
}
