using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Analysis;

namespace IntunePackager.UI.ViewModels;

public partial class AnalysisViewModel : ObservableObject
{
    private readonly InstallerAnalyzerService _analyzerService;
    private readonly ILogger<AnalysisViewModel> _logger;

    [ObservableProperty] private bool _isAnalyzing;
    [ObservableProperty] private string _filePath = string.Empty;
    [ObservableProperty] private string _analysisOutput = "Select an installer file to analyze.";
    [ObservableProperty] private InstallerAnalysisResult? _result;

    public AnalysisViewModel(InstallerAnalyzerService analyzerService, ILogger<AnalysisViewModel> logger)
    {
        _analyzerService = analyzerService;
        _logger = logger;
    }

    [RelayCommand]
    private async Task BrowseAndAnalyzeAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Installer Files (*.exe;*.msi;*.msp;*.msix)|*.exe;*.msi;*.msp;*.msix|All Files (*.*)|*.*",
            Title = "Select Installer to Analyze",
        };

        if (dialog.ShowDialog() == true)
        {
            FilePath = dialog.FileName;
            await AnalyzeAsync();
        }
    }

    public async Task AnalyzeFileAsync(string path)
    {
        FilePath = path;
        await AnalyzeAsync();
    }

    private async Task AnalyzeAsync()
    {
        if (string.IsNullOrEmpty(FilePath) || !File.Exists(FilePath))
            return;

        IsAnalyzing = true;
        AnalysisOutput = "Analyzing...";

        try
        {
            Result = await _analyzerService.AnalyzeAsync(FilePath);
            AnalysisOutput = FormatResult(Result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Analysis failed");
            AnalysisOutput = $"Error: {ex.Message}";
        }
        finally
        {
            IsAnalyzing = false;
        }
    }

    private string FormatResult(InstallerAnalysisResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"File: {Path.GetFileName(FilePath)}");
        sb.AppendLine($"Path: {FilePath}");
        sb.AppendLine();
        sb.AppendLine($"Installer Type: {result.InstallerType} (confidence: {result.TypeConfidence}%)");
        sb.AppendLine($"Product Name:   {result.ProductName ?? "Unknown"}");
        sb.AppendLine($"Version:        {result.ProductVersion ?? "Unknown"}");
        sb.AppendLine($"Publisher:      {result.Publisher ?? "Unknown"}");
        sb.AppendLine($"Description:    {result.Description ?? "Unknown"}");
        sb.AppendLine($"Install Dir:    {result.DefaultInstallDirectory ?? "Unknown"}");
        sb.AppendLine($"File Size:      {FormatBytes(result.FileSize)}");
        sb.AppendLine($"SHA256:         {result.Sha256Hash ?? "(skipped)"}");
        sb.AppendLine($"Requires Admin: {result.RequiresElevation}");
        sb.AppendLine();

        if (!string.IsNullOrEmpty(result.MsiProductCode))
        {
            sb.AppendLine("--- MSI Codes ---");
            sb.AppendLine($"Product Code: {result.MsiProductCode}");
            if (!string.IsNullOrEmpty(result.MsiUpgradeCode))
                sb.AppendLine($"Upgrade Code: {result.MsiUpgradeCode}");
            if (!string.IsNullOrEmpty(result.MsiPackageCode))
                sb.AppendLine($"Package Code: {result.MsiPackageCode}");
            sb.AppendLine();
        }

        sb.AppendLine("--- Suggested Commands ---");
        sb.AppendLine($"Install Args:   {result.SuggestedSilentInstallArgs ?? "N/A"}");
        sb.AppendLine($"Uninstall Args: {result.SuggestedSilentUninstallArgs ?? "N/A"}");
        sb.AppendLine();

        sb.AppendLine("--- Signature ---");
        sb.AppendLine($"Signed:    {result.IsSigned}");
        if (result.IsSigned)
        {
            sb.AppendLine($"Subject:   {result.SignatureSubject}");
            sb.AppendLine($"Issuer:    {result.SignatureIssuer}");
            sb.AppendLine($"Valid:     {result.SignatureValid}");
        }
        sb.AppendLine();

        if (result.MsiFeatures.Count > 0)
        {
            sb.AppendLine($"--- MSI Features ({result.MsiFeatures.Count}) ---");
            foreach (var f in result.MsiFeatures.Take(20))
                sb.AppendLine($"  • {f.Name}{(string.IsNullOrEmpty(f.Title) ? "" : $" — {f.Title}")}");
            if (result.MsiFeatures.Count > 20)
                sb.AppendLine($"  ... ({result.MsiFeatures.Count - 20} more)");
            sb.AppendLine();
        }

        if (result.PotentialRegistryKeys.Count > 0)
        {
            sb.AppendLine($"--- Registry Keys ({result.PotentialRegistryKeys.Count}) ---");
            foreach (var k in result.PotentialRegistryKeys.Take(20))
                sb.AppendLine($"  • {k}");
            if (result.PotentialRegistryKeys.Count > 20)
                sb.AppendLine($"  ... ({result.PotentialRegistryKeys.Count - 20} more)");
            sb.AppendLine();
        }

        if (result.SizeOptimizations.Count > 0)
        {
            sb.AppendLine("--- Size Optimization Suggestions ---");
            foreach (var opt in result.SizeOptimizations)
            {
                sb.AppendLine($"  [{opt.Category}] {opt.Description}");
                if (!string.IsNullOrEmpty(opt.SuggestedAction))
                    sb.AppendLine($"     → {opt.SuggestedAction}");
            }
            sb.AppendLine();
        }

        if (result.Warnings.Count > 0)
        {
            sb.AppendLine("--- Warnings ---");
            foreach (var w in result.Warnings)
                sb.AppendLine($"  ⚠ {w}");
        }

        return sb.ToString();
    }

    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
