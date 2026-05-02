using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Security;
using IntunePackager.Core.Settings;

namespace IntunePackager.Core.Packaging;

/// <summary>
/// Service for creating .intunewin packages using IntuneWinAppUtil.
/// </summary>
public class IntunePackageService
{
    private readonly ILogger<IntunePackageService> _logger;
    private readonly FileHasher _hasher;
    private readonly PathValidator _pathValidator;
    private readonly ISettingsService _settings;
    private string? _explicitToolPath;

    public IntunePackageService(
        ILogger<IntunePackageService> logger,
        FileHasher hasher,
        PathValidator pathValidator,
        ISettingsService settings)
    {
        _logger = logger;
        _hasher = hasher;
        _pathValidator = pathValidator;
        _settings = settings;
    }

    public event EventHandler<PackagingProgressEventArgs>? ProgressChanged;

    /// <summary>
    /// Path to IntuneWinAppUtil.exe — first user setting, then explicit override, then bundled.
    /// </summary>
    public async Task<string> ResolveToolPathAsync(CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(_explicitToolPath) && File.Exists(_explicitToolPath))
            return _explicitToolPath;

        var configured = await _settings.GetStringAsync(SettingKeys.IntuneWinAppUtilPath, null, cancellationToken);
        if (!string.IsNullOrEmpty(configured) && File.Exists(configured))
            return configured;

        return GetBundledToolPath();
    }

    public void SetToolPath(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("IntuneWinAppUtil.exe not found", path);
        _explicitToolPath = path;
        _logger.LogInformation("IntuneWinAppUtil path set to: {Path}", path);
    }

    public async Task<bool> IsToolAvailableAsync(CancellationToken cancellationToken = default)
    {
        var path = await ResolveToolPathAsync(cancellationToken);
        return File.Exists(path);
    }

    public async Task<string?> GetToolVersionAsync(CancellationToken cancellationToken = default)
    {
        var toolPath = await ResolveToolPathAsync(cancellationToken);
        if (!File.Exists(toolPath))
            return null;

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = toolPath,
                Arguments = "-v",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            return output.Trim();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not get IntuneWinAppUtil version");
            return null;
        }
    }

    public async Task<PackagingResult> CreatePackageAsync(
        PackagingConfig config,
        CancellationToken cancellationToken = default,
        IProgress<string>? progress = null,
        IProgress<int>? percentProgress = null)
    {
        var result = new PackagingResult();
        var stopwatch = Stopwatch.StartNew();
        var logBuilder = new StringBuilder();

        void Log(string message)
        {
            logBuilder.AppendLine($"[{DateTime.Now:HH:mm:ss.fff}] {message}");
            _logger.LogDebug("{Message}", message);
            progress?.Report(message);
            ProgressChanged?.Invoke(this, new PackagingProgressEventArgs(message));
        }

        try
        {
            Log("Starting packaging operation...");
            percentProgress?.Report(5);

            if (!ValidatePaths(config, result, Log))
                return result;

            var toolPath = await ResolveToolPathAsync(cancellationToken);
            if (!File.Exists(toolPath))
            {
                result.ErrorMessage = "IntuneWinAppUtil.exe not found. Configure its path in Settings or use the auto-download.";
                Log($"ERROR: {result.ErrorMessage}");
                return result;
            }

            Log($"Using IntuneWinAppUtil: {toolPath}");
            percentProgress?.Report(10);

            result.SourceFolderSize = await CalculateFolderSizeAsync(config.SourceFolder, cancellationToken);
            Log($"Source folder size: {result.SourceFolderSize / (1024.0 * 1024.0):F2} MB");

            result.IncludedFiles = Directory.GetFiles(config.SourceFolder, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(config.SourceFolder, f))
                .ToList();
            Log($"Files to package: {result.IncludedFiles.Count}");
            percentProgress?.Report(20);

            Directory.CreateDirectory(config.OutputFolder);

            var args = BuildArguments(config);
            Log("Executing IntuneWinAppUtil...");
            percentProgress?.Report(30);

            var (exitCode, output, error) = await RunToolAsync(toolPath, args, cancellationToken, Log);

            logBuilder.AppendLine("--- IntuneWinAppUtil Output ---");
            logBuilder.AppendLine(output);

            if (!string.IsNullOrEmpty(error))
            {
                logBuilder.AppendLine("--- Errors ---");
                logBuilder.AppendLine(error);
            }

            if (exitCode != 0)
            {
                result.ErrorMessage = $"IntuneWinAppUtil exited with code {exitCode}";
                Log($"ERROR: {result.ErrorMessage}");
                result.Log = logBuilder.ToString();
                return result;
            }

            percentProgress?.Report(80);

            var outputPath = LocateOutputFile(config, Log, cancellationToken);
            if (outputPath is null)
            {
                result.ErrorMessage = "Output .intunewin file not found in output folder or temp location";
                Log($"ERROR: {result.ErrorMessage}");
                result.Log = logBuilder.ToString();
                return result;
            }

            result.OutputPath = outputPath;
            result.OutputFileSize = new FileInfo(outputPath).Length;
            result.CompressionRatio = result.SourceFolderSize > 0
                ? (double)result.SourceFolderSize / Math.Max(1, result.OutputFileSize)
                : 1.0;

            Log($"Output file: {outputPath}");
            Log($"Output size: {result.OutputFileSize / (1024.0 * 1024.0):F2} MB");
            Log($"Compression ratio: {result.CompressionRatio:F2}x");

            percentProgress?.Report(90);

            Log("Computing SHA256 hash...");
            result.OutputFileHash = await _hasher.ComputeHashAsync(outputPath, cancellationToken);
            Log($"SHA256: {result.OutputFileHash}");

            result.Success = true;
            percentProgress?.Report(100);
            Log("Packaging completed successfully!");
        }
        catch (OperationCanceledException)
        {
            result.ErrorMessage = "Packaging was cancelled";
            Log("Packaging cancelled by user");
        }
        catch (Exception ex)
        {
            result.ErrorMessage = ex.Message;
            Log($"ERROR: {ex.Message}");
            _logger.LogError(ex, "Packaging failed");
        }
        finally
        {
            stopwatch.Stop();
            result.PackagingTimeMs = stopwatch.ElapsedMilliseconds;
            result.Log = logBuilder.ToString();
            Log($"Total time: {stopwatch.Elapsed.TotalSeconds:F1} seconds");
        }

        return result;
    }

    private static string? LocateOutputFile(PackagingConfig config, Action<string> log, CancellationToken cancellationToken)
    {
        var expectedName = Path.GetFileNameWithoutExtension(config.SetupFile) + ".intunewin";
        var outputPath = Path.Combine(config.OutputFolder, expectedName);

        if (File.Exists(outputPath))
            return outputPath;

        log($"Expected file not found at {outputPath}, searching for any .intunewin files in {config.OutputFolder}");

        var files = Directory.GetFiles(config.OutputFolder, "*.intunewin");
        if (files.Length > 0)
        {
            var newest = files.OrderByDescending(f => new FileInfo(f).LastWriteTime).First();
            log($"Using most recent file: {newest}");
            return newest;
        }

        // IntuneWinAppUtil sometimes creates files in a temp folder when given certain paths.
        var tempFolder = Path.GetTempPath();
        var tempDirs = Directory.GetDirectories(tempFolder, "*", SearchOption.TopDirectoryOnly)
            .Where(d => Directory.Exists(Path.Combine(d, "IntuneWinPackage", "Contents")));

        foreach (var tempDir in tempDirs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var contentsPath = Path.Combine(tempDir, "IntuneWinPackage", "Contents");
            var tempFiles = Directory.GetFiles(contentsPath, "*.intunewin");
            if (tempFiles.Length > 0)
            {
                var tempFile = tempFiles.OrderByDescending(f => new FileInfo(f).LastWriteTime).First();
                var destPath = Path.Combine(config.OutputFolder, Path.GetFileName(tempFile));
                File.Copy(tempFile, destPath, overwrite: true);
                log($"Recovered package from temp: {destPath}");
                return destPath;
            }
        }

        return null;
    }

    private bool ValidatePaths(PackagingConfig config, PackagingResult result, Action<string> log)
    {
        var sourceValidation = _pathValidator.ValidatePath(config.SourceFolder, mustExist: true);
        if (!sourceValidation.IsValid)
        {
            result.ErrorMessage = $"Invalid source folder: {sourceValidation.Error}";
            log($"ERROR: {result.ErrorMessage}");
            return false;
        }

        var setupFilePath = Path.Combine(config.SourceFolder, config.SetupFile);
        if (!File.Exists(setupFilePath) && !File.Exists(config.SetupFile))
        {
            result.ErrorMessage = $"Setup file not found: {config.SetupFile}";
            log($"ERROR: {result.ErrorMessage}");
            return false;
        }

        var outputValidation = _pathValidator.ValidatePath(config.OutputFolder);
        if (!outputValidation.IsValid)
        {
            result.ErrorMessage = $"Invalid output folder: {outputValidation.Error}";
            log($"ERROR: {result.ErrorMessage}");
            return false;
        }

        return true;
    }

    private static string BuildArguments(PackagingConfig config)
    {
        var args = new StringBuilder();
        args.Append("-c ").Append(QuoteArg(config.SourceFolder)).Append(' ');
        args.Append("-s ").Append(QuoteArg(config.SetupFile)).Append(' ');
        args.Append("-o ").Append(QuoteArg(config.OutputFolder)).Append(' ');

        if (!string.IsNullOrEmpty(config.CatalogFolder))
            args.Append("-a ").Append(QuoteArg(config.CatalogFolder)).Append(' ');

        if (config.QuietMode)
            args.Append("-q");

        return args.ToString().TrimEnd();
    }

    private static string QuoteArg(string value)
    {
        if (value.Contains('"'))
            value = value.Replace("\"", string.Empty);
        return $"\"{value}\"";
    }

    private async Task<(int ExitCode, string Output, string Error)> RunToolAsync(
        string toolPath,
        string arguments,
        CancellationToken cancellationToken,
        Action<string> log)
    {
        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        var startInfo = new ProcessStartInfo
        {
            FileName = toolPath,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(toolPath),
        };

        using var process = new Process { StartInfo = startInfo };

        process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                outputBuilder.AppendLine(e.Data);
                log(e.Data);
            }
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
                errorBuilder.AppendLine(e.Data);
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        return (process.ExitCode, outputBuilder.ToString(), errorBuilder.ToString());
    }

    private static Task<long> CalculateFolderSizeAsync(string folderPath, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            long total = 0;
            foreach (var file in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try { total += new FileInfo(file).Length; } catch { }
            }
            return total;
        }, cancellationToken);

    internal static string GetBundledToolPath()
    {
        var possiblePaths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "IntuneWinAppUtil.exe"),
            Path.Combine(AppContext.BaseDirectory, "Resources", "IntuneWinAppUtil.exe"),
            Path.Combine(AppContext.BaseDirectory, "Tools", "IntuneWinAppUtil.exe"),
            Path.Combine(Environment.CurrentDirectory, "IntuneWinAppUtil.exe"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IntunePackager", "Tools", "IntuneWinAppUtil.exe"),
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
                return path;
        }

        return Path.Combine(AppContext.BaseDirectory, "Resources", "IntuneWinAppUtil.exe");
    }
}
