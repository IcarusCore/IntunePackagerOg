using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Analysis;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Detection;
using IntunePackager.Core.Packaging;
using IntunePackager.Core.Settings;
using IntunePackager.Core.Templates;
using IntunePackager.UI.Services;

namespace IntunePackager.UI.ViewModels;

public enum BatchItemStatus
{
    Pending,
    Analyzing,
    Packaging,
    Success,
    Failed,
    Skipped,
}

public partial class BatchInstallerItem : ObservableObject
{
    public string FilePath { get; }
    public string FileName => Path.GetFileName(FilePath);

    [ObservableProperty] private BatchItemStatus _status = BatchItemStatus.Pending;
    [ObservableProperty] private string _statusText = "Pending";
    [ObservableProperty] private InstallerAnalysisResult? _analysis;
    [ObservableProperty] private string? _outputPath;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private bool _selected = true;

    public BatchInstallerItem(string filePath)
    {
        FilePath = filePath;
    }

    public void SetStatus(BatchItemStatus status, string? message = null)
    {
        Status = status;
        StatusText = message ?? status.ToString();
    }
}

public partial class BatchProcessViewModel : ObservableObject
{
    private readonly InstallerAnalyzerService _analyzer;
    private readonly IntunePackageService _packageService;
    private readonly DetectionRuleGenerator _ruleGenerator;
    private readonly TemplateService _templateService;
    private readonly PackageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogService;
    private readonly ILogger<BatchProcessViewModel> _logger;

    [ObservableProperty] private string _sourceFolder = string.Empty;
    [ObservableProperty] private string _outputFolder = string.Empty;
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems))]
    private ObservableCollection<BatchInstallerItem> _items = new();
    [ObservableProperty] private string _statusMessage = "Drop a folder of installers here, or click Browse.";
    [ObservableProperty] private int _completedCount;
    [ObservableProperty] private int _failedCount;

    public bool HasItems => Items.Count > 0;

    private CancellationTokenSource? _cts;

    public BatchProcessViewModel(
        InstallerAnalyzerService analyzer,
        IntunePackageService packageService,
        DetectionRuleGenerator ruleGenerator,
        TemplateService templateService,
        PackageRepository repository,
        ISettingsService settings,
        IDialogService dialogService,
        ILogger<BatchProcessViewModel> logger)
    {
        _analyzer = analyzer;
        _packageService = packageService;
        _ruleGenerator = ruleGenerator;
        _templateService = templateService;
        _repository = repository;
        _settings = settings;
        _dialogService = dialogService;
        _logger = logger;

        _ = SafeInitDefaultsAsync();
    }

    private async Task SafeInitDefaultsAsync()
    {
        try
        {
            await InitDefaultsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize batch defaults");
            OutputFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "IntunePackages");
            StatusMessage = $"Settings unavailable; using default output folder.";
        }
    }

    private async Task InitDefaultsAsync()
    {
        OutputFolder = await _settings.GetStringAsync(SettingKeys.OutputDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "IntunePackages"))
            ?? string.Empty;
    }

    [RelayCommand]
    private void BrowseSourceFolder()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select a folder containing installer files",
            UseDescriptionForTitle = true,
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            SourceFolder = dialog.SelectedPath;
            ScanFolder();
        }
    }

    [RelayCommand]
    private void BrowseOutputFolder()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select output folder",
            UseDescriptionForTitle = true,
            SelectedPath = OutputFolder,
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            OutputFolder = dialog.SelectedPath;
    }

    public void OnFolderDropped(string folder)
    {
        SourceFolder = folder;
        ScanFolder();
    }

    public void OnFilesDropped(IEnumerable<string> files)
    {
        Items.Clear();
        foreach (var f in files.Where(IsInstallerFile))
            Items.Add(new BatchInstallerItem(f));
        OnPropertyChanged(nameof(HasItems));
        StatusMessage = $"{Items.Count} installer(s) ready.";
    }

    [RelayCommand]
    private void ScanFolder()
    {
        Items.Clear();
        if (string.IsNullOrEmpty(SourceFolder) || !Directory.Exists(SourceFolder))
        {
            StatusMessage = "Source folder not found.";
            return;
        }
        foreach (var f in Directory.GetFiles(SourceFolder).Where(IsInstallerFile))
            Items.Add(new BatchInstallerItem(f));
        OnPropertyChanged(nameof(HasItems));
        StatusMessage = $"{Items.Count} installer(s) found in {SourceFolder}.";
    }

    [RelayCommand]
    private async Task ProcessAllAsync()
    {
        if (IsProcessing) return;
        if (string.IsNullOrEmpty(OutputFolder))
        {
            await _dialogService.ShowErrorAsync("Output folder required", "Please select an output folder for the .intunewin files.");
            return;
        }

        var todo = Items.Where(i => i.Selected).ToList();
        if (todo.Count == 0) return;

        Directory.CreateDirectory(OutputFolder);

        _cts = new CancellationTokenSource();
        IsProcessing = true;
        CompletedCount = 0;
        FailedCount = 0;
        StatusMessage = $"Starting batch ({todo.Count} items)...";

        try
        {
            for (int i = 0; i < todo.Count; i++)
            {
                if (_cts.Token.IsCancellationRequested) break;
                var item = todo[i];
                StatusMessage = $"[{i + 1}/{todo.Count}] {item.FileName}";

                try
                {
                    item.SetStatus(BatchItemStatus.Analyzing, "Analyzing...");
                    var analysis = await _analyzer.AnalyzeAsync(item.FilePath, _cts.Token);
                    item.Analysis = analysis;
                    if (!analysis.Success)
                    {
                        item.SetStatus(BatchItemStatus.Failed, analysis.ErrorMessage ?? "Analysis failed");
                        item.ErrorMessage = analysis.ErrorMessage;
                        FailedCount++;
                        continue;
                    }

                    item.SetStatus(BatchItemStatus.Packaging, "Packaging...");
                    var sourceDir = Path.GetDirectoryName(item.FilePath)!;
                    var setupName = Path.GetFileName(item.FilePath);
                    var subOutput = Path.Combine(OutputFolder, Path.GetFileNameWithoutExtension(setupName));
                    Directory.CreateDirectory(subOutput);

                    var config = new PackagingConfig
                    {
                        SourceFolder = sourceDir,
                        SetupFile = setupName,
                        OutputFolder = subOutput,
                        QuietMode = true,
                    };

                    var result = await _packageService.CreatePackageAsync(config, _cts.Token);
                    if (!result.Success)
                    {
                        item.SetStatus(BatchItemStatus.Failed, result.ErrorMessage ?? "Packaging failed");
                        item.ErrorMessage = result.ErrorMessage;
                        FailedCount++;
                        continue;
                    }

                    item.OutputPath = result.OutputPath;
                    await SaveToDatabaseAsync(item, analysis, result, _cts.Token);
                    item.SetStatus(BatchItemStatus.Success, "Success");
                    CompletedCount++;
                }
                catch (OperationCanceledException)
                {
                    item.SetStatus(BatchItemStatus.Skipped, "Cancelled");
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Batch item failed: {File}", item.FilePath);
                    item.SetStatus(BatchItemStatus.Failed, ex.Message);
                    item.ErrorMessage = ex.Message;
                    FailedCount++;
                }
            }
        }
        finally
        {
            IsProcessing = false;
            StatusMessage = $"Done. {CompletedCount} succeeded, {FailedCount} failed.";
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private void Clear()
    {
        Items.Clear();
        OnPropertyChanged(nameof(HasItems));
        StatusMessage = "Cleared.";
        CompletedCount = 0;
        FailedCount = 0;
    }

    private async Task SaveToDatabaseAsync(
        BatchInstallerItem item,
        InstallerAnalysisResult analysis,
        PackagingResult result,
        CancellationToken cancellationToken)
    {
        var template = await _templateService.FindMatchingTemplateAsync(item.FileName, cancellationToken);
        var setupName = item.FileName;

        var app = new PackagedApp
        {
            Name = template?.Name ?? analysis.ProductName ?? Path.GetFileNameWithoutExtension(setupName),
            Publisher = template?.Publisher ?? analysis.Publisher,
            Description = template?.Description ?? analysis.Description,
            InstallerType = analysis.InstallerType.ToString(),
            SourceFileName = setupName,
            SourceFilePath = item.FilePath,
            SourceFileHash = analysis.Sha256Hash ?? string.Empty,
            SourceFileSize = analysis.FileSize,
            InstallCommandLine = template?.DefaultInstallCommandLine?.Replace("<installer>", setupName)
                ?? BuildInstallCommand(analysis, setupName),
            UninstallCommandLine = template?.DefaultUninstallCommandLine ?? analysis.SuggestedSilentUninstallArgs,
            MsiProductCode = analysis.MsiProductCode,
            MsiUpgradeCode = analysis.MsiUpgradeCode,
            DefaultInstallLocation = analysis.DefaultInstallDirectory,
            IsSignedInstaller = analysis.IsSigned,
            SignatureSubject = analysis.SignatureSubject,
            TemplateId = template?.Id,
        };

        var version = new AppVersion
        {
            Version = analysis.ProductVersion ?? "1.0.0",
            IntunewinPath = result.OutputPath ?? string.Empty,
            IntunewinHash = result.OutputFileHash ?? string.Empty,
            IntunewinSize = result.OutputFileSize,
            SourceFolderSize = result.SourceFolderSize,
            CompressionRatio = result.CompressionRatio,
            PackagingTimeMs = result.PackagingTimeMs,
            PackagingSucceeded = true,
            PackagingLog = result.Log,
            IsCurrent = true,
        };

        var rules = _ruleGenerator.GenerateRules(analysis);
        await _repository.CreatePackageAsync(app, version, rules, cancellationToken: cancellationToken);
    }

    private static string BuildInstallCommand(InstallerAnalysisResult analysis, string setupName)
    {
        if (analysis.InstallerType == InstallerType.Msi)
            return $"msiexec /i \"{setupName}\" {analysis.SuggestedSilentInstallArgs}";
        return $"\"{setupName}\" {analysis.SuggestedSilentInstallArgs}";
    }

    private static bool IsInstallerFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".msi" or ".msp" or ".exe" or ".msix" or ".appx";
    }
}
