using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PeNet;

namespace IntunePackager.Core.Analysis;

/// <summary>
/// Analyzes EXE installers (Inno Setup, NSIS, InstallShield, WiX Burn, etc.)
/// </summary>
public class ExeAnalyzer
{
    private readonly ILogger<ExeAnalyzer> _logger;
    private readonly InstallerDetector _detector;

    private static readonly Regex GuidRegex = new(
        @"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}",
        RegexOptions.Compiled);

    public ExeAnalyzer(ILogger<ExeAnalyzer> logger, InstallerDetector detector)
    {
        _logger = logger;
        _detector = detector;
    }

    public InstallerAnalysisResult Analyze(string exePath)
    {
        var result = new InstallerAnalysisResult();

        if (!File.Exists(exePath))
        {
            result.Success = false;
            result.ErrorMessage = $"File not found: {exePath}";
            return result;
        }

        try
        {
            _logger.LogInformation("Analyzing EXE: {ExePath}", exePath);

            var (installerType, confidence) = _detector.DetectInstallerType(exePath);
            result.InstallerType = installerType;
            result.TypeConfidence = confidence;

            ExtractPeInfo(exePath, result);

            var fileStrings = StringExtractor.Extract(exePath);

            switch (installerType)
            {
                case InstallerType.InnoSetup:
                    AnalyzeInnoSetup(fileStrings, result);
                    break;
                case InstallerType.Nsis:
                    AnalyzeNsis(fileStrings, result);
                    break;
                case InstallerType.InstallShield:
                    AnalyzeInstallShield(result);
                    break;
                case InstallerType.WixBurn:
                    AnalyzeWixBurn(fileStrings, result);
                    break;
                default:
                    AnalyzeGenericExe(fileStrings, result);
                    break;
            }

            result.SuggestedSilentInstallArgs ??= InstallerDetector.GetSuggestedSilentArgs(installerType);
            result.SuggestedSilentUninstallArgs ??= InstallerDetector.GetSuggestedUninstallArgs(installerType);

            result.Success = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing EXE: {ExePath}", exePath);
            result.Success = false;
            result.ErrorMessage = $"Error: {ex.Message}";
        }

        return result;
    }

    private void ExtractPeInfo(string exePath, InstallerAnalysisResult result)
    {
        try
        {
            // Most setup executables require elevation. We don't crack the manifest XML here
            // (would require P/Invoke into the resource API); instead we default to true and
            // refine to false only if we can prove a per-user install pattern.
            result.RequiresElevation = true;

            try
            {
                _ = new PeFile(exePath);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "PeFile parse failed; continuing");
            }

            var fileVersionInfo = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);

            if (!string.IsNullOrEmpty(fileVersionInfo.ProductName))
                result.ProductName = fileVersionInfo.ProductName;
            if (!string.IsNullOrEmpty(fileVersionInfo.ProductVersion))
                result.ProductVersion = fileVersionInfo.ProductVersion;
            if (!string.IsNullOrEmpty(fileVersionInfo.CompanyName))
                result.Publisher = fileVersionInfo.CompanyName;
            if (!string.IsNullOrEmpty(fileVersionInfo.FileDescription))
                result.Description = fileVersionInfo.FileDescription;

            if (string.IsNullOrEmpty(result.ProductVersion) && fileVersionInfo.FileMajorPart > 0)
            {
                result.ProductVersion = $"{fileVersionInfo.FileMajorPart}.{fileVersionInfo.FileMinorPart}.{fileVersionInfo.FileBuildPart}.{fileVersionInfo.FilePrivatePart}";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting PE info");
            result.Warnings.Add("Could not extract PE version information");
        }
    }

    private void AnalyzeInnoSetup(string fileStrings, InstallerAnalysisResult result)
    {
        var versionMatch = Regex.Match(fileStrings, @"Inno Setup Setup Data \((\d+\.\d+\.\d+)\)", RegexOptions.IgnoreCase);
        if (versionMatch.Success)
            result.Warnings.Add($"Inno Setup version: {versionMatch.Groups[1].Value}");

        var appNameMatch = Regex.Match(fileStrings, @"AppName=([^\r\n]+)", RegexOptions.IgnoreCase);
        if (appNameMatch.Success && string.IsNullOrEmpty(result.ProductName))
            result.ProductName = appNameMatch.Groups[1].Value.Trim();

        var installDirMatch = Regex.Match(fileStrings, @"DefaultDirName=([^\r\n]+)", RegexOptions.IgnoreCase);
        if (installDirMatch.Success)
        {
            var dir = installDirMatch.Groups[1].Value.Trim();
            dir = dir.Replace("{pf}", "%ProgramFiles%")
                     .Replace("{pf32}", "%ProgramFiles(x86)%")
                     .Replace("{pf64}", "%ProgramFiles%")
                     .Replace("{app}", string.Empty)
                     .Replace("{commonpf}", "%ProgramFiles%")
                     .Replace("{localappdata}", "%LocalAppData%")
                     .Replace("{userappdata}", "%AppData%");
            result.DefaultInstallDirectory = dir;
            result.PotentialDirectories.Add(dir);
        }

        if (!string.IsNullOrEmpty(result.DefaultInstallDirectory))
        {
            result.PotentialFiles.Add("unins000.exe");
            result.PotentialFiles.Add("unins000.dat");
        }

        if (!string.IsNullOrEmpty(result.ProductName))
        {
            var safeAppName = Regex.Replace(result.ProductName, @"[^a-zA-Z0-9]", string.Empty);
            result.PotentialRegistryKeys.Add($"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{safeAppName}_is1");
        }

        result.SuggestedSilentInstallArgs = "/VERYSILENT /NORESTART /SP- /SUPPRESSMSGBOXES";
        result.SuggestedSilentUninstallArgs = "/VERYSILENT /NORESTART";
    }

    private void AnalyzeNsis(string fileStrings, InstallerAnalysisResult result)
    {
        var versionMatch = Regex.Match(fileStrings, @"NSIS (\d+\.\d+)", RegexOptions.IgnoreCase);
        if (versionMatch.Success)
            result.Warnings.Add($"NSIS version: {versionMatch.Groups[1].Value}");

        var installDirMatch = Regex.Match(fileStrings, @"InstallDir\s+""?([^""\r\n]+)""?", RegexOptions.IgnoreCase);
        if (installDirMatch.Success)
        {
            var dir = installDirMatch.Groups[1].Value.Trim();
            dir = dir.Replace("$PROGRAMFILES", "%ProgramFiles%")
                     .Replace("$PROGRAMFILES64", "%ProgramFiles%")
                     .Replace("$PROGRAMFILES32", "%ProgramFiles(x86)%")
                     .Replace("$LOCALAPPDATA", "%LocalAppData%")
                     .Replace("$APPDATA", "%AppData%");
            result.DefaultInstallDirectory = dir;
            result.PotentialDirectories.Add(dir);
        }

        result.PotentialFiles.Add("Uninstall.exe");
        result.PotentialFiles.Add("uninst.exe");

        result.SuggestedSilentInstallArgs = "/S";
        result.SuggestedSilentUninstallArgs = "/S";
    }

    private void AnalyzeInstallShield(InstallerAnalysisResult result)
    {
        result.SuggestedSilentInstallArgs = "/s /v\"/qn /norestart\"";
        result.SuggestedSilentUninstallArgs = "/s";
        result.Warnings.Add("InstallShield detected - silent install parameters may vary by version");
    }

    private void AnalyzeWixBurn(string fileStrings, InstallerAnalysisResult result)
    {
        result.SuggestedSilentInstallArgs = "/quiet /norestart";
        result.SuggestedSilentUninstallArgs = "/uninstall /quiet /norestart";

        var productCodeMatch = GuidRegex.Match(fileStrings);
        if (productCodeMatch.Success)
        {
            result.MsiProductCode = productCodeMatch.Value;
            result.Warnings.Add($"Found embedded MSI Product Code: {productCodeMatch.Value}");
        }
    }

    private void AnalyzeGenericExe(string fileStrings, InstallerAnalysisResult result)
    {
        result.SuggestedSilentInstallArgs = "/S /silent /quiet /q /passive";
        result.SuggestedSilentUninstallArgs = "/S /silent /quiet /uninstall";
        result.Warnings.Add("Unknown installer type - suggested parameters may not work. Test manually.");

        var guidMatches = GuidRegex.Matches(fileStrings);
        foreach (Match match in guidMatches.Take(5))
            result.Warnings.Add($"Found GUID (possible product code): {match.Value}");
    }
}

/// <summary>
/// Extracts printable ASCII and UTF-16LE strings from the head of a binary file.
/// Used for installer fingerprinting (Inno Setup markers, NSIS markers, etc).
/// </summary>
internal static class StringExtractor
{
    private const int MaxReadSize = 2 * 1024 * 1024;

    public static string Extract(string filePath)
    {
        var sb = new StringBuilder();

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var length = (int)Math.Min(MaxReadSize, fs.Length);
            var buffer = ArrayPool<byte>.Shared.Rent(length);

            try
            {
                var read = 0;
                while (read < length)
                {
                    var n = fs.Read(buffer, read, length - read);
                    if (n == 0) break;
                    read += n;
                }

                AppendAsciiStrings(buffer.AsSpan(0, read), sb);
                AppendUtf16Strings(buffer.AsSpan(0, read), sb);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
        catch
        {
            // Best-effort string extraction.
        }

        return sb.ToString();
    }

    private static void AppendAsciiStrings(ReadOnlySpan<byte> buffer, StringBuilder sb)
    {
        var current = new StringBuilder();
        foreach (var b in buffer)
        {
            if (b >= 32 && b < 127)
            {
                current.Append((char)b);
            }
            else
            {
                if (current.Length >= 4)
                {
                    sb.Append(current);
                    sb.Append('\n');
                }
                current.Clear();
            }
        }
        if (current.Length >= 4)
        {
            sb.Append(current);
            sb.Append('\n');
        }
    }

    private static void AppendUtf16Strings(ReadOnlySpan<byte> buffer, StringBuilder sb)
    {
        var current = new StringBuilder();
        for (int i = 0; i + 1 < buffer.Length; i += 2)
        {
            char c = (char)(buffer[i] | (buffer[i + 1] << 8));
            if (c >= 32 && c < 127)
            {
                current.Append(c);
            }
            else
            {
                if (current.Length >= 4)
                {
                    sb.Append(current);
                    sb.Append('\n');
                }
                current.Clear();
            }
        }
        if (current.Length >= 4)
        {
            sb.Append(current);
            sb.Append('\n');
        }
    }
}
