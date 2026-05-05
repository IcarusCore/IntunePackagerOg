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

public partial class PackageWizardViewModel : ObservableObject
{
    private readonly ILogger<PackageWizardViewModel> _logger;
    private readonly InstallerAnalyzerService _analyzerService;
    private readonly IntunePackageService _packageService;
    private readonly PackageValidator _packageValidator;
    private readonly DetectionRuleGenerator _ruleGenerator;
    private readonly TemplateService _templateService;
    private readonly PackageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NextButtonText))]
    private int _currentStep = 1;
    [ObservableProperty] private bool _canGoBack;
    [ObservableProperty] private bool _canGoNext = true;
    [ObservableProperty] private string _sourceFolder = string.Empty;
    [ObservableProperty] private string _setupFileName = string.Empty;
    [ObservableProperty] private bool _isDragOver;
    [ObservableProperty] private InstallerAnalysisResult? _analysisResult;
    [ObservableProperty] private bool _isAnalyzing;
    [ObservableProperty] private AppTemplate? _matchedTemplate;
    [ObservableProperty] private string _appName = string.Empty;
    [ObservableProperty] private string _publisher = string.Empty;
    [ObservableProperty] private string _version = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _installCommandLine = string.Empty;
    [ObservableProperty] private string _uninstallCommandLine = string.Empty;
    [ObservableProperty] private ObservableCollection<DetectionRule> _detectionRules = new();
    [ObservableProperty] private DetectionRule? _selectedDetectionRule;
    [ObservableProperty] private string _detectionScript = string.Empty;
    [ObservableProperty] private string _uninstallScript = string.Empty;
    [ObservableProperty] private string _outputFolder = string.Empty;
    [ObservableProperty] private bool _isPackaging;
    [ObservableProperty] private int _packagingProgress;
    [ObservableProperty] private string _packagingStatus = string.Empty;
    [ObservableProperty] private ObservableCollection<string> _logMessages = new();
    [ObservableProperty] private PackagingResult? _packagingResult;
    [ObservableProperty] private PackageValidationResult? _validationResult;
    [ObservableProperty] private bool _packageCompleted;
    [ObservableProperty] private string _preInstallScript = string.Empty;
    [ObservableProperty] private string _postInstallScript = string.Empty;

    private CancellationTokenSource? _cts;

    public string NextButtonText => CurrentStep switch
    {
        5 => "Create Package",
        _ => "Next →",
    };

    public PackageWizardViewModel(
        ILogger<PackageWizardViewModel> logger,
        InstallerAnalyzerService analyzerService,
        IntunePackageService packageService,
        PackageValidator packageValidator,
        DetectionRuleGenerator ruleGenerator,
        TemplateService templateService,
        PackageRepository repository,
        ISettingsService settings,
        IDialogService dialogService)
    {
        _logger = logger;
        _analyzerService = analyzerService;
        _packageService = packageService;
        _packageValidator = packageValidator;
        _ruleGenerator = ruleGenerator;
        _templateService = templateService;
        _repository = repository;
        _settings = settings;
        _dialogService = dialogService;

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
            _logger.LogError(ex, "Failed to initialize wizard defaults");
            OutputFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "IntunePackages");
        }
    }

    private async Task InitDefaultsAsync()
    {
        OutputFolder = await _settings.GetStringAsync(SettingKeys.LastUsedOutputFolder,
            await _settings.GetStringAsync(SettingKeys.OutputDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "IntunePackages")))
            ?? string.Empty;
    }

    public void OnFolderDropped(string folder)
    {
        SourceFolder = folder;
        AutoDetectSetupFile();
    }

    public void OnFileDropped(string filePath)
    {
        SourceFolder = Path.GetDirectoryName(filePath) ?? string.Empty;
        SetupFileName = Path.GetFileName(filePath);
    }

    [RelayCommand]
    private void BrowseSourceFolder()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Source Folder",
            UseDescriptionForTitle = true,
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            SourceFolder = dialog.SelectedPath;
            AutoDetectSetupFile();
        }
    }

    [RelayCommand]
    private void BrowseSetupFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select Setup File",
            Filter = "Installers (*.exe;*.msi)|*.exe;*.msi|All Files (*.*)|*.*",
            InitialDirectory = string.IsNullOrEmpty(SourceFolder) ? null : SourceFolder,
        };
        if (dialog.ShowDialog() == true)
        {
            if (string.IsNullOrEmpty(SourceFolder))
                SourceFolder = Path.GetDirectoryName(dialog.FileName) ?? string.Empty;
            SetupFileName = Path.GetFileName(dialog.FileName);
        }
    }

    [RelayCommand]
    private void BrowseOutputFolder()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Output Folder",
            UseDescriptionForTitle = true,
            SelectedPath = OutputFolder,
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            OutputFolder = dialog.SelectedPath;
    }

    private void AutoDetectSetupFile()
    {
        if (string.IsNullOrEmpty(SourceFolder) || !Directory.Exists(SourceFolder)) return;
        var files = Directory.GetFiles(SourceFolder)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".msi" or ".exe")
            .OrderBy(f => Path.GetExtension(f).ToLowerInvariant() == ".msi" ? 0 : 1)
            .ToList();
        if (files.Count > 0) SetupFileName = Path.GetFileName(files[0]);
    }

    [RelayCommand]
    private async Task GoNextAsync()
    {
        switch (CurrentStep)
        {
            case 1:
                if (await ValidateStep1Async()) { await AnalyzeInstallerAsync(); CurrentStep = 2; }
                break;
            case 2:
                ApplyAnalysisToConfig(); CurrentStep = 3;
                break;
            case 3:
                GenerateDetectionRules(); CurrentStep = 4;
                break;
            case 4:
                CurrentStep = 5;
                break;
            case 5:
                await CreatePackageAsync();
                break;
        }
        UpdateNavigationState();
    }

    [RelayCommand]
    private void GoBack()
    {
        if (CurrentStep > 1)
        {
            CurrentStep--;
            UpdateNavigationState();
        }
    }

    private void UpdateNavigationState()
    {
        CanGoBack = CurrentStep > 1 && !IsPackaging;
        CanGoNext = !IsPackaging && !IsAnalyzing;
    }

    private async Task<bool> ValidateStep1Async()
    {
        if (string.IsNullOrEmpty(SourceFolder))
        { await _dialogService.ShowErrorAsync("Error", "Please select a source folder."); return false; }
        if (!Directory.Exists(SourceFolder))
        { await _dialogService.ShowErrorAsync("Error", "Source folder does not exist."); return false; }
        if (string.IsNullOrEmpty(SetupFileName))
        { await _dialogService.ShowErrorAsync("Error", "Please select a setup file."); return false; }
        if (!File.Exists(Path.Combine(SourceFolder, SetupFileName)))
        { await _dialogService.ShowErrorAsync("Error", "Setup file not found in source folder."); return false; }
        return true;
    }

    private async Task AnalyzeInstallerAsync()
    {
        var setupPath = Path.Combine(SourceFolder, SetupFileName);
        try
        {
            IsAnalyzing = true;
            UpdateNavigationState();
            AnalysisResult = await _analyzerService.AnalyzeAsync(setupPath);
            MatchedTemplate = await _templateService.FindMatchingTemplateAsync(SetupFileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Analysis error");
            await _dialogService.ShowErrorAsync("Analysis Error", ex.Message);
        }
        finally
        {
            IsAnalyzing = false;
            UpdateNavigationState();
        }
    }

    private void ApplyAnalysisToConfig()
    {
        if (AnalysisResult == null) return;
        AppName = MatchedTemplate?.Name ?? AnalysisResult.ProductName ?? Path.GetFileNameWithoutExtension(SetupFileName);
        Publisher = MatchedTemplate?.Publisher ?? AnalysisResult.Publisher ?? string.Empty;
        Version = AnalysisResult.ProductVersion ?? "1.0.0";
        Description = MatchedTemplate?.Description ?? AnalysisResult.Description ?? string.Empty;

        var installer = SetupFileName;
        InstallCommandLine = MatchedTemplate?.DefaultInstallCommandLine?.Replace("<installer>", installer)
            ?? (AnalysisResult.InstallerType == InstallerType.Msi
                ? $"msiexec /i \"{installer}\" {AnalysisResult.SuggestedSilentInstallArgs}"
                : $"\"{installer}\" {AnalysisResult.SuggestedSilentInstallArgs}");

        UninstallCommandLine = MatchedTemplate?.DefaultUninstallCommandLine
            ?? (AnalysisResult.InstallerType == InstallerType.Msi && !string.IsNullOrEmpty(AnalysisResult.MsiProductCode)
                ? $"msiexec /x {AnalysisResult.MsiProductCode} /qn /norestart"
                : AnalysisResult.SuggestedSilentUninstallArgs ?? string.Empty);
    }

    private void GenerateDetectionRules()
    {
        if (AnalysisResult == null) return;
        var rules = _ruleGenerator.GenerateRules(AnalysisResult);
        DetectionRules = new ObservableCollection<DetectionRule>(rules);
        DetectionScript = _ruleGenerator.GenerateDetectionScript(AnalysisResult);
        UninstallScript = _ruleGenerator.GenerateUninstallScript(AnalysisResult);
        if (DetectionRules.Count > 0)
            SelectedDetectionRule = DetectionRules.FirstOrDefault(r => r.IsPrimary) ?? DetectionRules[0];
    }

    [RelayCommand]
    private void CopyDetectionScript()
    {
        if (!string.IsNullOrEmpty(DetectionScript))
            System.Windows.Clipboard.SetText(DetectionScript);
    }

    [RelayCommand]
    private async Task SaveDetectionScriptAsync()
    {
        if (string.IsNullOrEmpty(DetectionScript)) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save Detection Script",
            Filter = "PowerShell Script (*.ps1)|*.ps1",
            FileName = $"{AppName}_Detection.ps1".Replace(" ", "_"),
        };
        if (dialog.ShowDialog() == true)
            await File.WriteAllTextAsync(dialog.FileName, DetectionScript);
    }

    [RelayCommand]
    private void CopyUninstallScript()
    {
        if (!string.IsNullOrEmpty(UninstallScript))
            System.Windows.Clipboard.SetText(UninstallScript);
    }

    [RelayCommand]
    private async Task SaveUninstallScriptAsync()
    {
        if (string.IsNullOrEmpty(UninstallScript)) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save Uninstall Script",
            Filter = "PowerShell Script (*.ps1)|*.ps1",
            FileName = $"{AppName}_Uninstall.ps1".Replace(" ", "_"),
        };
        if (dialog.ShowDialog() == true)
            await File.WriteAllTextAsync(dialog.FileName, UninstallScript);
    }

    private async Task CreatePackageAsync()
    {
        if (string.IsNullOrEmpty(OutputFolder))
        {
            await _dialogService.ShowErrorAsync("Error", "Please select an output folder.");
            return;
        }

        try
        {
            IsPackaging = true;
            PackageCompleted = false;
            PackagingProgress = 0;
            PackagingStatus = "Initializing...";
            LogMessages.Clear();
            ValidationResult = null;
            _cts = new CancellationTokenSource();

            var quietMode = await _settings.GetBoolAsync(SettingKeys.QuietModeByDefault, defaultValue: true);

            var config = new PackagingConfig
            {
                SourceFolder = SourceFolder,
                SetupFile = SetupFileName,
                OutputFolder = OutputFolder,
                QuietMode = quietMode,
            };

            var progress = new Progress<string>(msg => { LogMessages.Add(msg); PackagingStatus = msg; });
            var percentProgress = new Progress<int>(p => PackagingProgress = p);

            PackagingResult = await _packageService.CreatePackageAsync(config, _cts.Token, progress, percentProgress);

            if (PackagingResult.Success)
            {
                await SaveToDatabaseAsync(_cts.Token);

                if (await _settings.GetBoolAsync(SettingKeys.ValidatePackageAfterCreate, defaultValue: true)
                    && !string.IsNullOrEmpty(PackagingResult.OutputPath))
                {
                    PackagingStatus = "Validating package...";
                    LogMessages.Add("Validating .intunewin structure...");
                    ValidationResult = await _packageValidator.ValidateAsync(PackagingResult.OutputPath, _cts.Token);
                    if (ValidationResult.IsValid)
                        LogMessages.Add("✓ Package validated.");
                    else
                        foreach (var err in ValidationResult.Errors)
                            LogMessages.Add($"⚠ {err}");
                }

                await _settings.SetAsync(SettingKeys.LastUsedSourceFolder, SourceFolder);
                await _settings.SetAsync(SettingKeys.LastUsedOutputFolder, OutputFolder);

                PackagingStatus = "Packaging completed successfully!";
                PackagingProgress = 100;
                PackageCompleted = true;
                LogMessages.Add($"SUCCESS: Package created at {PackagingResult.OutputPath}");
                LogMessages.Add($"File size: {PackagingResult.OutputFileSize / (1024.0 * 1024.0):F2} MB");
                LogMessages.Add($"SHA256: {PackagingResult.OutputFileHash}");
            }
            else
            {
                PackagingStatus = $"Failed: {PackagingResult.ErrorMessage}";
                LogMessages.Add($"FAILED: {PackagingResult.ErrorMessage}");
            }
        }
        catch (OperationCanceledException)
        {
            PackagingStatus = "Cancelled";
            LogMessages.Add("Packaging cancelled by user");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Packaging error");
            PackagingStatus = $"Error: {ex.Message}";
            LogMessages.Add($"ERROR: {ex.Message}");
        }
        finally
        {
            IsPackaging = false;
            _cts?.Dispose();
            _cts = null;
            UpdateNavigationState();
        }
    }

    [RelayCommand]
    private void CancelPackaging() => _cts?.Cancel();

    [RelayCommand]
    private void OpenOutputFolder()
    {
        var path = PackagingResult?.OutputPath;
        if (string.IsNullOrEmpty(path)) return;
        if (File.Exists(path))
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true,
            });
        }
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        CurrentStep = 1;
        SourceFolder = string.Empty;
        SetupFileName = string.Empty;
        AnalysisResult = null;
        MatchedTemplate = null;
        AppName = string.Empty;
        Publisher = string.Empty;
        Version = string.Empty;
        Description = string.Empty;
        InstallCommandLine = string.Empty;
        UninstallCommandLine = string.Empty;
        DetectionRules.Clear();
        DetectionScript = string.Empty;
        UninstallScript = string.Empty;
        PackagingResult = null;
        ValidationResult = null;
        PackageCompleted = false;
        LogMessages.Clear();
        PreInstallScript = string.Empty;
        PostInstallScript = string.Empty;
        await SafeInitDefaultsAsync();
        UpdateNavigationState();
    }

    private async Task SaveToDatabaseAsync(CancellationToken cancellationToken)
    {
        if (PackagingResult == null || !PackagingResult.Success) return;
        try
        {
            var app = new PackagedApp
            {
                Name = AppName,
                Publisher = Publisher,
                Description = Description,
                InstallerType = AnalysisResult?.InstallerType.ToString() ?? "Unknown",
                SourceFileName = SetupFileName,
                SourceFilePath = Path.Combine(SourceFolder, SetupFileName),
                SourceFileHash = AnalysisResult?.Sha256Hash ?? string.Empty,
                SourceFileSize = AnalysisResult?.FileSize ?? 0,
                InstallCommandLine = InstallCommandLine,
                UninstallCommandLine = UninstallCommandLine,
                MsiProductCode = AnalysisResult?.MsiProductCode,
                MsiUpgradeCode = AnalysisResult?.MsiUpgradeCode,
                DefaultInstallLocation = AnalysisResult?.DefaultInstallDirectory,
                IsSignedInstaller = AnalysisResult?.IsSigned ?? false,
                SignatureSubject = AnalysisResult?.SignatureSubject,
                TemplateId = MatchedTemplate?.Id,
            };

            var version = new AppVersion
            {
                Version = Version,
                IntunewinPath = PackagingResult.OutputPath ?? string.Empty,
                IntunewinHash = PackagingResult.OutputFileHash ?? string.Empty,
                IntunewinSize = PackagingResult.OutputFileSize,
                SourceFolderSize = PackagingResult.SourceFolderSize,
                CompressionRatio = PackagingResult.CompressionRatio,
                PackagingTimeMs = PackagingResult.PackagingTimeMs,
                PackagingSucceeded = true,
                PackagingLog = PackagingResult.Log,
                IsCurrent = true,
            };

            var scripts = new List<InstallScript>();
            if (!string.IsNullOrWhiteSpace(PreInstallScript))
                scripts.Add(new InstallScript
                {
                    ScriptType = ScriptType.PreInstall,
                    Name = "Pre-install",
                    Content = PreInstallScript,
                    FileExtension = ".ps1",
                    IsEnabled = true,
                });
            if (!string.IsNullOrWhiteSpace(PostInstallScript))
                scripts.Add(new InstallScript
                {
                    ScriptType = ScriptType.PostInstall,
                    Name = "Post-install",
                    Content = PostInstallScript,
                    FileExtension = ".ps1",
                    IsEnabled = true,
                });

            await _repository.CreatePackageAsync(app, version, DetectionRules, scripts, cancellationToken);
            _logger.LogInformation("Saved package to database: {Name}", AppName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving to database");
        }
    }
}
