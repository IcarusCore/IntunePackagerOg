using Microsoft.Extensions.Logging;
using IntunePackager.Core.Security;
using IntunePackager.Core.Settings;

namespace IntunePackager.Core.Analysis;

/// <summary>
/// Main service for analyzing installer files. Coordinates the appropriate analyzer
/// based on file type and adds file metadata, hash, and signature information.
/// </summary>
public class InstallerAnalyzerService
{
    private readonly ILogger<InstallerAnalyzerService> _logger;
    private readonly InstallerDetector _detector;
    private readonly MsiAnalyzer _msiAnalyzer;
    private readonly ExeAnalyzer _exeAnalyzer;
    private readonly FileHasher _hasher;
    private readonly SignatureValidator _signatureValidator;
    private readonly ISettingsService _settings;

    public InstallerAnalyzerService(
        ILogger<InstallerAnalyzerService> logger,
        InstallerDetector detector,
        MsiAnalyzer msiAnalyzer,
        ExeAnalyzer exeAnalyzer,
        FileHasher hasher,
        SignatureValidator signatureValidator,
        ISettingsService settings)
    {
        _logger = logger;
        _detector = detector;
        _msiAnalyzer = msiAnalyzer;
        _exeAnalyzer = exeAnalyzer;
        _hasher = hasher;
        _signatureValidator = signatureValidator;
        _settings = settings;
    }

    public async Task<InstallerAnalysisResult> AnalyzeAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            return new InstallerAnalysisResult
            {
                Success = false,
                ErrorMessage = $"File not found: {filePath}",
            };
        }

        _logger.LogInformation("Starting analysis of: {FilePath}", filePath);

        try
        {
            var fileInfo = new FileInfo(filePath);

            var (installerType, _) = _detector.DetectInstallerType(filePath);

            InstallerAnalysisResult result = installerType switch
            {
                InstallerType.Msi => _msiAnalyzer.Analyze(filePath),
                InstallerType.Msp => _msiAnalyzer.Analyze(filePath),
                _ => _exeAnalyzer.Analyze(filePath),
            };

            result.FileSize = fileInfo.Length;
            result.Sha256Hash = await _hasher.ComputeHashAsync(filePath, cancellationToken);

            var validateSignatures = await _settings.GetBoolAsync(SettingKeys.ValidateSignatures, defaultValue: true, cancellationToken);
            if (validateSignatures)
            {
                var enableRevocation = await _settings.GetBoolAsync(SettingKeys.EnableOnlineRevocationCheck, defaultValue: false, cancellationToken);
                var signatureResult = await _signatureValidator.ValidateAsync(filePath, enableRevocation, cancellationToken);

                result.IsSigned = signatureResult.IsSigned;
                result.SignatureValid = signatureResult.IsValid;
                result.SignatureSubject = signatureResult.Subject;
                result.SignatureIssuer = signatureResult.Issuer;
                result.SignatureTimestamp = signatureResult.Timestamp;

                if (!signatureResult.IsSigned)
                    result.Warnings.Add("Installer is not digitally signed");
                else if (!signatureResult.IsValid)
                    result.Warnings.Add($"Digital signature validation failed: {signatureResult.ValidationError}");
            }

            GenerateSizeOptimizations(filePath, result);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing installer: {FilePath}", filePath);
            return new InstallerAnalysisResult
            {
                Success = false,
                ErrorMessage = $"Analysis failed: {ex.Message}",
            };
        }
    }

    public async Task<Dictionary<string, InstallerAnalysisResult>> AnalyzeFolderAsync(
        string folderPath,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<string, InstallerAnalysisResult>();

        if (!Directory.Exists(folderPath))
        {
            _logger.LogWarning("Folder not found: {FolderPath}", folderPath);
            return results;
        }

        var installerFiles = Directory.GetFiles(folderPath)
            .Where(IsInstallerFile)
            .ToList();

        _logger.LogInformation("Found {Count} installer files in {Folder}", installerFiles.Count, folderPath);

        for (int i = 0; i < installerFiles.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = installerFiles[i];
            progress?.Report($"[{i + 1}/{installerFiles.Count}] {Path.GetFileName(file)}");
            results[file] = await AnalyzeAsync(file, cancellationToken);
        }

        return results;
    }

    private static bool IsInstallerFile(string filePath)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension is ".msi" or ".msp" or ".exe" or ".msix" or ".appx";
    }

    private static void GenerateSizeOptimizations(string filePath, InstallerAnalysisResult result)
    {
        var fileInfo = new FileInfo(filePath);
        var sizeMB = fileInfo.Length / (1024.0 * 1024.0);

        if (sizeMB > 500)
        {
            result.SizeOptimizations.Add(new SizeOptimizationRecommendation
            {
                Category = "Large File",
                Description = $"Installer is {sizeMB:F1} MB. Consider if all components are needed.",
                SuggestedAction = "Review if you can use a smaller/minimal installer or exclude optional components",
            });
        }

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        if (extension == ".exe" && result.InstallerType == InstallerType.SelfExtractingArchive)
        {
            result.SizeOptimizations.Add(new SizeOptimizationRecommendation
            {
                Category = "Self-Extracting Archive",
                Description = "Self-extracting archives may contain redundantly compressed data",
                SuggestedAction = "Consider extracting and repackaging without the self-extractor overhead",
            });
        }

        var folder = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(folder))
        {
            try
            {
                var siblingFiles = Directory.GetFiles(folder);
                var totalSize = siblingFiles.Sum(f => new FileInfo(f).Length);
                var otherFilesSize = totalSize - fileInfo.Length;

                if (otherFilesSize > 10 * 1024 * 1024)
                {
                    result.SizeOptimizations.Add(new SizeOptimizationRecommendation
                    {
                        Category = "Additional Files",
                        Description = $"Source folder contains {otherFilesSize / (1024.0 * 1024.0):F1} MB of additional files",
                        PotentialSavingsBytes = otherFilesSize,
                        SuggestedAction = "Review if all files in the source folder are necessary for installation",
                    });
                }

                var unnecessaryExtensions = new[] { ".pdb", ".log", ".tmp", ".bak", ".md" };
                var unnecessaryFiles = siblingFiles
                    .Where(f => unnecessaryExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .ToList();

                if (unnecessaryFiles.Count > 0)
                {
                    var unnecessarySize = unnecessaryFiles.Sum(f => new FileInfo(f).Length);
                    result.SizeOptimizations.Add(new SizeOptimizationRecommendation
                    {
                        Category = "Unnecessary Files",
                        Description = $"Found {unnecessaryFiles.Count} potentially unnecessary files ({unnecessarySize / 1024.0:F1} KB)",
                        PotentialSavingsBytes = unnecessarySize,
                        SuggestedAction = "Consider excluding .pdb, .log, .tmp, .bak files from the package",
                    });
                }
            }
            catch
            {
                // Best-effort size analysis.
            }
        }
    }
}
