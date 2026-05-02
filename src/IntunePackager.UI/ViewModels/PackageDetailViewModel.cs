using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Packaging;
using IntunePackager.UI.Services;

namespace IntunePackager.UI.ViewModels;

public partial class PackageDetailViewModel : ObservableObject
{
    private readonly PackageRepository _repository;
    private readonly IDialogService _dialogService;
    private readonly ILogger<PackageDetailViewModel> _logger;

    [ObservableProperty] private PackagedApp? _package;
    [ObservableProperty] private ObservableCollection<AppVersion> _versions = new();
    [ObservableProperty] private ObservableCollection<DetectionRule> _detectionRules = new();
    [ObservableProperty] private ObservableCollection<InstallScript> _installScripts = new();
    [ObservableProperty] private AppVersion? _selectedVersion;
    [ObservableProperty] private DetectionRule? _selectedDetectionRule;
    [ObservableProperty] private InstallScript? _selectedScript;
    [ObservableProperty] private string _selectedScriptContent = string.Empty;

    public PackageDetailViewModel(
        PackageRepository repository,
        IDialogService dialogService,
        ILogger<PackageDetailViewModel> logger)
    {
        _repository = repository;
        _dialogService = dialogService;
        _logger = logger;
    }

    public async Task LoadAsync(int packagedAppId)
    {
        try
        {
            var app = await _repository.GetWithDetailsAsync(packagedAppId);
            Package = app;
            Versions = app == null
                ? new ObservableCollection<AppVersion>()
                : new ObservableCollection<AppVersion>(app.Versions.OrderByDescending(v => v.CreatedAt));
            DetectionRules = app == null
                ? new ObservableCollection<DetectionRule>()
                : new ObservableCollection<DetectionRule>(app.DetectionRules);
            InstallScripts = app == null
                ? new ObservableCollection<InstallScript>()
                : new ObservableCollection<InstallScript>(app.InstallScripts.OrderBy(s => s.ScriptType));
            SelectedVersion = Versions.FirstOrDefault();
            SelectedDetectionRule = DetectionRules.FirstOrDefault(r => r.IsPrimary) ?? DetectionRules.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load package details");
        }
    }

    partial void OnSelectedScriptChanged(InstallScript? value)
    {
        SelectedScriptContent = value?.Content ?? string.Empty;
    }

    [RelayCommand]
    private async Task AddScriptAsync()
    {
        if (Package == null) return;
        var script = new InstallScript
        {
            PackagedAppId = Package.Id,
            ScriptType = ScriptType.PreInstall,
            Name = "New script",
            Content = "# Pre-install script\n",
            FileExtension = ".ps1",
            IsEnabled = true,
        };
        await _repository.SaveInstallScriptAsync(script);
        InstallScripts.Add(script);
        SelectedScript = script;
    }

    [RelayCommand]
    private async Task SaveScriptAsync()
    {
        if (SelectedScript == null) return;
        SelectedScript.Content = SelectedScriptContent;
        await _repository.SaveInstallScriptAsync(SelectedScript);
        await _dialogService.ShowInfoAsync("Saved", "Script saved.");
    }

    [RelayCommand]
    private async Task DeleteScriptAsync()
    {
        if (SelectedScript == null) return;
        if (!await _dialogService.ShowConfirmAsync("Delete Script", $"Delete script '{SelectedScript.Name}'?"))
            return;

        await _repository.DeleteInstallScriptAsync(SelectedScript.Id);
        InstallScripts.Remove(SelectedScript);
        SelectedScript = null;
    }

    [RelayCommand]
    private void OpenIntunewin()
    {
        if (SelectedVersion == null) return;
        var path = SelectedVersion.IntunewinPath;
        if (string.IsNullOrEmpty(path)) return;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true,
            });
        }
    }
}
