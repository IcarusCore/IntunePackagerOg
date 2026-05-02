using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Templates;

namespace IntunePackager.UI.ViewModels;

public partial class TemplateEditorViewModel : ObservableObject
{
    private readonly TemplateService _templateService;
    private AppTemplate? _editing;

    [ObservableProperty] private string _windowTitle = "New Template";
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string? _publisher;
    [ObservableProperty] private string? _description;
    [ObservableProperty] private string? _category;
    [ObservableProperty] private string? _expectedInstallerType;
    [ObservableProperty] private string? _sourceFilePatterns;
    [ObservableProperty] private string? _defaultInstallCommandLine;
    [ObservableProperty] private string? _defaultUninstallCommandLine;
    [ObservableProperty] private string? _expectedInstallLocation;
    [ObservableProperty] private string? _detectionFilePathsJson;
    [ObservableProperty] private string? _detectionRegistryPathsJson;
    [ObservableProperty] private string? _packagingNotes;
    [ObservableProperty] private string? _documentationUrl;
    [ObservableProperty] private bool _isBuiltIn;

    public event EventHandler<bool>? RequestClose;

    public TemplateEditorViewModel(TemplateService templateService)
    {
        _templateService = templateService;
    }

    public void LoadNew()
    {
        _editing = null;
        WindowTitle = "New Template";
        Name = string.Empty;
        Publisher = null;
        Description = null;
        Category = null;
        ExpectedInstallerType = "MSI";
        SourceFilePatterns = null;
        DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart";
        DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart";
        ExpectedInstallLocation = null;
        DetectionFilePathsJson = null;
        DetectionRegistryPathsJson = null;
        PackagingNotes = null;
        DocumentationUrl = null;
        IsBuiltIn = false;
    }

    public void Load(AppTemplate template)
    {
        _editing = template;
        WindowTitle = template.IsBuiltIn ? $"View Template: {template.Name}" : $"Edit Template: {template.Name}";
        Name = template.Name;
        Publisher = template.Publisher;
        Description = template.Description;
        Category = template.Category;
        ExpectedInstallerType = template.ExpectedInstallerType;
        SourceFilePatterns = template.SourceFilePatterns;
        DefaultInstallCommandLine = template.DefaultInstallCommandLine;
        DefaultUninstallCommandLine = template.DefaultUninstallCommandLine;
        ExpectedInstallLocation = template.ExpectedInstallLocation;
        DetectionFilePathsJson = template.DetectionFilePathsJson;
        DetectionRegistryPathsJson = template.DetectionRegistryPathsJson;
        PackagingNotes = template.PackagingNotes;
        DocumentationUrl = template.DocumentationUrl;
        IsBuiltIn = template.IsBuiltIn;
    }

    public async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
            return;

        if (_editing == null)
        {
            var t = new AppTemplate
            {
                Name = Name,
                Publisher = Publisher,
                Description = Description,
                Category = Category,
                ExpectedInstallerType = ExpectedInstallerType,
                SourceFilePatterns = SourceFilePatterns,
                DefaultInstallCommandLine = DefaultInstallCommandLine,
                DefaultUninstallCommandLine = DefaultUninstallCommandLine,
                ExpectedInstallLocation = ExpectedInstallLocation,
                DetectionFilePathsJson = DetectionFilePathsJson,
                DetectionRegistryPathsJson = DetectionRegistryPathsJson,
                PackagingNotes = PackagingNotes,
                DocumentationUrl = DocumentationUrl,
                IsActive = true,
            };
            await _templateService.CreateTemplateAsync(t);
        }
        else
        {
            if (_editing.IsBuiltIn) return;
            _editing.Name = Name;
            _editing.Publisher = Publisher;
            _editing.Description = Description;
            _editing.Category = Category;
            _editing.ExpectedInstallerType = ExpectedInstallerType;
            _editing.SourceFilePatterns = SourceFilePatterns;
            _editing.DefaultInstallCommandLine = DefaultInstallCommandLine;
            _editing.DefaultUninstallCommandLine = DefaultUninstallCommandLine;
            _editing.ExpectedInstallLocation = ExpectedInstallLocation;
            _editing.DetectionFilePathsJson = DetectionFilePathsJson;
            _editing.DetectionRegistryPathsJson = DetectionRegistryPathsJson;
            _editing.PackagingNotes = PackagingNotes;
            _editing.DocumentationUrl = DocumentationUrl;
            await _templateService.UpdateTemplateAsync(_editing);
        }
    }

    [RelayCommand]
    private void Save() => RequestClose?.Invoke(this, !IsBuiltIn && !string.IsNullOrWhiteSpace(Name));

    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(this, false);
}
