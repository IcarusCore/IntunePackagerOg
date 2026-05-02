using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Templates;
using IntunePackager.UI.Services;

namespace IntunePackager.UI.ViewModels;

public partial class TemplatesViewModel : ObservableObject
{
    private readonly TemplateService _templateService;
    private readonly IDialogService _dialogService;
    private readonly IServiceProvider _services;
    private readonly ILogger<TemplatesViewModel> _logger;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredTemplates))]
    private ObservableCollection<AppTemplate> _templates = new();
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private AppTemplate? _selectedTemplate;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredTemplates))]
    private string _searchText = string.Empty;

    public IEnumerable<AppTemplate> FilteredTemplates =>
        string.IsNullOrWhiteSpace(SearchText)
            ? Templates
            : Templates.Where(t =>
                  (t.Name?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                  (t.Publisher?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                  (t.Category?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false));

    public bool CanEdit => SelectedTemplate != null;
    public bool CanDelete => SelectedTemplate != null && !SelectedTemplate.IsBuiltIn;

    public TemplatesViewModel(
        TemplateService templateService,
        IDialogService dialogService,
        IServiceProvider services,
        ILogger<TemplatesViewModel> logger)
    {
        _templateService = templateService;
        _dialogService = dialogService;
        _services = services;
        _logger = logger;
    }

    [RelayCommand]
    public async Task LoadTemplatesAsync()
    {
        IsLoading = true;
        try
        {
            var templates = await _templateService.GetAllTemplatesAsync();
            Templates = new ObservableCollection<AppTemplate>(templates);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load templates");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task NewTemplateAsync()
    {
        var editor = _services.GetRequiredService<TemplateEditorViewModel>();
        editor.LoadNew();
        if (await ShowEditorAsync(editor))
            await LoadTemplatesAsync();
    }

    [RelayCommand]
    private async Task EditTemplateAsync()
    {
        if (SelectedTemplate == null) return;
        var editor = _services.GetRequiredService<TemplateEditorViewModel>();
        editor.Load(SelectedTemplate);
        if (await ShowEditorAsync(editor))
            await LoadTemplatesAsync();
    }

    [RelayCommand]
    private async Task DeleteTemplateAsync()
    {
        if (SelectedTemplate == null || SelectedTemplate.IsBuiltIn) return;
        if (!await _dialogService.ShowConfirmAsync("Delete Template",
                $"Delete template '{SelectedTemplate.Name}'? This cannot be undone."))
            return;

        await _templateService.DeleteTemplateAsync(SelectedTemplate.Id);
        Templates.Remove(SelectedTemplate);
        SelectedTemplate = null;
    }

    [RelayCommand]
    private async Task ExportTemplatesAsync()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Templates",
            Filter = "JSON files (*.json)|*.json",
            FileName = "intune-packager-templates.json",
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var json = await _templateService.ExportTemplatesAsync();
            await File.WriteAllTextAsync(dialog.FileName, json);
            await _dialogService.ShowInfoAsync("Export Complete", $"Templates exported to {dialog.FileName}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Export failed");
            await _dialogService.ShowErrorAsync("Export Failed", ex.Message);
        }
    }

    [RelayCommand]
    private async Task ImportTemplatesAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Templates",
            Filter = "JSON files (*.json)|*.json",
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var json = await File.ReadAllTextAsync(dialog.FileName);
            var count = await _templateService.ImportTemplatesAsync(json);
            await _dialogService.ShowInfoAsync("Import Complete", $"Imported {count} new template(s).");
            await LoadTemplatesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Import failed");
            await _dialogService.ShowErrorAsync("Import Failed", ex.Message);
        }
    }

    private async Task<bool> ShowEditorAsync(TemplateEditorViewModel editor)
    {
        var window = new Views.TemplateEditorWindow
        {
            DataContext = editor,
            Owner = System.Windows.Application.Current.MainWindow,
        };
        editor.RequestClose += (_, save) => window.DialogResult = save;
        var ok = window.ShowDialog() == true;
        if (ok) await editor.SaveAsync();
        return ok;
    }
}
