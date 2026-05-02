using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.UI.ViewModels;

public partial class DetectionRuleViewModel : ObservableObject
{
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;
    private readonly ILogger<DetectionRuleViewModel> _logger;

    [ObservableProperty] private string _detectionScript = "# No detection rules generated yet.\n# Package an app first to see detection rules here.";
    [ObservableProperty] private string _statusMessage = "Package an application to generate detection rules";
    [ObservableProperty] private ObservableCollection<PackagedApp> _packages = new();
    [ObservableProperty] private PackagedApp? _selectedPackage;

    public DetectionRuleViewModel(
        IDbContextFactory<PackageDbContext> contextFactory,
        ILogger<DetectionRuleViewModel> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    [RelayCommand]
    public async Task LoadPackagesAsync()
    {
        try
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            var packages = await context.PackagedApps
                .Include(p => p.DetectionRules)
                .OrderByDescending(p => p.UpdatedAt)
                .Take(50)
                .ToListAsync();
            Packages = new ObservableCollection<PackagedApp>(packages);

            if (packages.Count > 0)
                StatusMessage = "Select a package to view its detection rules";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load packages");
        }
    }

    [RelayCommand]
    private void CopyScript()
    {
        if (!string.IsNullOrEmpty(DetectionScript))
            System.Windows.Clipboard.SetText(DetectionScript);
    }

    [RelayCommand]
    private async Task SaveScriptAsync()
    {
        if (string.IsNullOrEmpty(DetectionScript)) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save Detection Script",
            Filter = "PowerShell Script (*.ps1)|*.ps1",
            FileName = $"{(SelectedPackage?.Name ?? "detection")}.ps1".Replace(" ", "_"),
        };
        if (dialog.ShowDialog() == true)
            await System.IO.File.WriteAllTextAsync(dialog.FileName, DetectionScript);
    }

    partial void OnSelectedPackageChanged(PackagedApp? value)
    {
        if (value == null)
        {
            DetectionScript = "# No detection rules generated yet.\n# Package an app first to see detection rules here.";
            return;
        }

        var scriptRule = value.DetectionRules.FirstOrDefault(r => r.RuleType == DetectionRuleType.Script);
        if (scriptRule != null && !string.IsNullOrEmpty(scriptRule.ScriptContent))
        {
            DetectionScript = scriptRule.ScriptContent;
            StatusMessage = $"Detection script for {value.Name}";
        }
        else
        {
            DetectionScript = $"# No script-based detection rule found for {value.Name}";
            StatusMessage = $"No script rule available for {value.Name}";
        }
    }
}
