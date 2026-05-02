using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using WixToolset.Dtf.WindowsInstaller;
using MsiDatabase = WixToolset.Dtf.WindowsInstaller.Database;

namespace IntunePackager.Core.Analysis;

/// <summary>
/// Analyzes MSI (Windows Installer) packages to extract metadata, features, and properties.
/// </summary>
public class MsiAnalyzer
{
    private readonly ILogger<MsiAnalyzer> _logger;

    private static readonly Regex GuidRegex = new(
        @"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}",
        RegexOptions.Compiled);

    public MsiAnalyzer(ILogger<MsiAnalyzer> logger)
    {
        _logger = logger;
    }

    public InstallerAnalysisResult Analyze(string msiPath)
    {
        var result = new InstallerAnalysisResult
        {
            InstallerType = InstallerType.Msi,
            TypeConfidence = 100,
        };

        if (!File.Exists(msiPath))
        {
            result.Success = false;
            result.ErrorMessage = $"File not found: {msiPath}";
            return result;
        }

        try
        {
            _logger.LogInformation("Analyzing MSI: {MsiPath}", msiPath);

            using var database = new MsiDatabase(msiPath, DatabaseOpenMode.ReadOnly);

            ExtractSummaryInfo(database, result);
            ExtractProperties(database, result);
            ExtractFeatures(database, result);
            ExtractFileInfo(database, result);
            ExtractRegistryInfo(database, result);
            ExtractDirectoryInfo(database, result);

            // For MSI, store only args (the wizard composes the full command line).
            result.SuggestedSilentInstallArgs = "/qn /norestart ALLUSERS=1";
            result.SuggestedSilentUninstallArgs = "/qn /norestart";

            result.Success = true;
            _logger.LogInformation("MSI analysis completed successfully. Product: {ProductName} v{Version}",
                result.ProductName, result.ProductVersion);
        }
        catch (InstallerException ex)
        {
            _logger.LogError(ex, "Windows Installer error analyzing MSI: {MsiPath}", msiPath);
            result.Success = false;
            result.ErrorMessage = $"MSI analysis error: {ex.Message}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing MSI: {MsiPath}", msiPath);
            result.Success = false;
            result.ErrorMessage = $"Error: {ex.Message}";
        }

        return result;
    }

    private void ExtractSummaryInfo(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            var summaryInfo = database.SummaryInfo;

            result.ProductName = summaryInfo.Subject;
            result.Publisher = summaryInfo.Author;
            result.Description = summaryInfo.Comments;

            var revisionNumber = summaryInfo.RevisionNumber;
            if (!string.IsNullOrEmpty(revisionNumber))
            {
                var guidMatch = GuidRegex.Match(revisionNumber);
                if (guidMatch.Success)
                {
                    result.MsiPackageCode = guidMatch.Value;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting summary info");
            result.Warnings.Add("Could not extract some summary information");
        }
    }

    private void ExtractProperties(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            if (!database.Tables.Contains("Property"))
                return;

            using var view = database.OpenView("SELECT `Property`, `Value` FROM `Property`");
            view.Execute();

            foreach (var record in view)
            {
                using (record)
                {
                    var property = record.GetString(1);
                    var value = record.GetString(2);

                    if (string.IsNullOrEmpty(property))
                        continue;

                    result.MsiProperties[property] = value ?? string.Empty;

                    switch (property)
                    {
                        case "ProductCode":
                            result.MsiProductCode = value;
                            break;
                        case "UpgradeCode":
                            result.MsiUpgradeCode = value;
                            break;
                        case "ProductVersion":
                            result.ProductVersion = value;
                            break;
                        case "ProductName":
                            if (string.IsNullOrEmpty(result.ProductName))
                                result.ProductName = value;
                            break;
                        case "Manufacturer":
                            if (string.IsNullOrEmpty(result.Publisher))
                                result.Publisher = value;
                            break;
                        case "ARPINSTALLLOCATION":
                        case "INSTALLDIR":
                        case "INSTALLLOCATION":
                        case "TARGETDIR":
                            if (string.IsNullOrEmpty(result.DefaultInstallDirectory))
                                result.DefaultInstallDirectory = value;
                            break;
                        case "ALLUSERS":
                        case "MSIINSTALLPERUSER":
                            // MSIs that explicitly request per-machine install always need elevation.
                            if (value == "1" || value == "2")
                                result.RequiresElevation = true;
                            break;
                    }
                }
            }

            // Default: any MSI that installs to ProgramFiles or HKLM requires elevation.
            // We assume yes unless we can prove otherwise (per-user installs are rare for managed apps).
            if (!result.RequiresElevation)
                result.RequiresElevation = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting properties");
            result.Warnings.Add("Could not extract some properties");
        }
    }

    private void ExtractFeatures(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            if (!database.Tables.Contains("Feature"))
                return;

            using var view = database.OpenView(
                "SELECT `Feature`, `Feature_Parent`, `Title`, `Description`, `Level` FROM `Feature`");
            view.Execute();

            foreach (var record in view)
            {
                using (record)
                {
                    result.MsiFeatures.Add(new MsiFeatureInfo
                    {
                        Name = record.GetString(1) ?? string.Empty,
                        Parent = record.GetString(2),
                        Title = record.GetString(3),
                        Description = record.GetString(4),
                        Level = record.GetInteger(5),
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting features");
            result.Warnings.Add("Could not extract feature information");
        }
    }

    private void ExtractFileInfo(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            if (!database.Tables.Contains("File"))
                return;

            using var view = database.OpenView("SELECT `FileName` FROM `File`");
            view.Execute();

            int count = 0;
            const int maxFiles = 200;

            foreach (var record in view)
            {
                using (record)
                {
                    var fileName = record.GetString(1);
                    if (!string.IsNullOrEmpty(fileName))
                    {
                        var parts = fileName.Split('|');
                        var longName = parts.Length > 1 ? parts[1] : parts[0];
                        result.PotentialFiles.Add(longName);
                    }
                }

                count++;
                if (count >= maxFiles)
                {
                    result.Warnings.Add($"File list truncated to {maxFiles} entries");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting file info");
            result.Warnings.Add("Could not extract file information");
        }
    }

    private void ExtractRegistryInfo(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            if (!database.Tables.Contains("Registry"))
                return;

            using var view = database.OpenView("SELECT `Root`, `Key`, `Name` FROM `Registry`");
            view.Execute();

            int count = 0;
            const int maxKeys = 100;

            foreach (var record in view)
            {
                using (record)
                {
                    var root = record.GetInteger(1);
                    var key = record.GetString(2);

                    if (!string.IsNullOrEmpty(key))
                    {
                        var hive = root switch
                        {
                            0 => "HKCR",
                            1 => "HKCU",
                            2 => "HKLM",
                            3 => "HKU",
                            _ => "HKLM",
                        };

                        var fullKey = $"{hive}\\{key}";
                        if (!result.PotentialRegistryKeys.Contains(fullKey))
                            result.PotentialRegistryKeys.Add(fullKey);
                    }
                }

                count++;
                if (count >= maxKeys)
                {
                    result.Warnings.Add($"Registry list truncated to {maxKeys} unique entries");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting registry info");
            result.Warnings.Add("Could not extract registry information");
        }
    }

    private void ExtractDirectoryInfo(MsiDatabase database, InstallerAnalysisResult result)
    {
        try
        {
            if (!database.Tables.Contains("Directory"))
                return;

            var directories = new Dictionary<string, (string Parent, string Name)>();

            using var view = database.OpenView(
                "SELECT `Directory`, `Directory_Parent`, `DefaultDir` FROM `Directory`");
            view.Execute();

            foreach (var record in view)
            {
                using (record)
                {
                    var dirId = record.GetString(1);
                    var parentId = record.GetString(2);
                    var defaultDir = record.GetString(3);

                    if (!string.IsNullOrEmpty(dirId) && !string.IsNullOrEmpty(defaultDir))
                    {
                        var parts = defaultDir.Split('|');
                        var dirName = parts.Length > 1 ? parts[1] : parts[0];

                        if (dirName.Contains(':'))
                            dirName = dirName.Split(':')[0];

                        directories[dirId] = (parentId ?? string.Empty, dirName);
                    }
                }
            }

            var installDirIds = new[] { "INSTALLDIR", "INSTALLLOCATION", "APPDIR", "ProgramFilesFolder" };

            foreach (var dirId in installDirIds)
            {
                if (directories.ContainsKey(dirId))
                {
                    var path = ResolvePath(dirId, directories);
                    if (!string.IsNullOrEmpty(path))
                    {
                        result.DefaultInstallDirectory = path;
                        result.PotentialDirectories.Add(path);
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting directory info");
            result.Warnings.Add("Could not determine install directory");
        }
    }

    private static string ResolvePath(string dirId, Dictionary<string, (string Parent, string Name)> directories, int depth = 0)
    {
        if (depth > 10 || !directories.ContainsKey(dirId))
            return string.Empty;

        var (parent, name) = directories[dirId];

        var resolvedName = dirId switch
        {
            "ProgramFilesFolder" => "%ProgramFiles%",
            "ProgramFiles64Folder" => "%ProgramFiles%",
            "ProgramFiles6432Folder" => "%ProgramFiles(x86)%",
            "CommonFilesFolder" => "%CommonProgramFiles%",
            "CommonFiles64Folder" => "%CommonProgramFiles%",
            "SystemFolder" => "%SystemRoot%\\System32",
            "System64Folder" => "%SystemRoot%\\System32",
            "WindowsFolder" => "%SystemRoot%",
            "AppDataFolder" => "%AppData%",
            "LocalAppDataFolder" => "%LocalAppData%",
            "CommonAppDataFolder" => "%ProgramData%",
            "TempFolder" => "%Temp%",
            "TARGETDIR" => string.Empty,
            "SourceDir" => string.Empty,
            _ => name,
        };

        if (string.IsNullOrEmpty(parent) || parent == "TARGETDIR" || parent == "SourceDir")
            return resolvedName;

        var parentPath = ResolvePath(parent, directories, depth + 1);

        if (string.IsNullOrEmpty(parentPath))
            return resolvedName;

        if (string.IsNullOrEmpty(resolvedName) || resolvedName == ".")
            return parentPath;

        return Path.Combine(parentPath, resolvedName);
    }
}
