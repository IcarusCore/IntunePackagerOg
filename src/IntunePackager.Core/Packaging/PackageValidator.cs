using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace IntunePackager.Core.Packaging;

/// <summary>
/// Result of package validation
/// </summary>
public class PackageValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public IntunewinMetadata? Metadata { get; set; }
}

/// <summary>
/// Metadata extracted from an .intunewin package
/// </summary>
public class IntunewinMetadata
{
    public string? FileName { get; set; }
    public long UnencryptedContentSize { get; set; }
    public string? SetupFile { get; set; }
    public string? EncryptionKey { get; set; }
    public string? MacKey { get; set; }
    public string? InitializationVector { get; set; }
    public string? Mac { get; set; }
    public string? ProfileIdentifier { get; set; }
    public string? FileDigest { get; set; }
    public string? FileDigestAlgorithm { get; set; }
}

/// <summary>
/// Validates .intunewin packages to ensure they are properly formatted
/// </summary>
public class PackageValidator
{
    private readonly ILogger<PackageValidator> _logger;

    public PackageValidator(ILogger<PackageValidator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Validate an .intunewin package
    /// </summary>
    public async Task<PackageValidationResult> ValidateAsync(
        string packagePath, 
        CancellationToken cancellationToken = default)
    {
        var result = new PackageValidationResult();

        if (!File.Exists(packagePath))
        {
            result.Errors.Add($"Package file not found: {packagePath}");
            return result;
        }

        if (!packagePath.EndsWith(".intunewin", StringComparison.OrdinalIgnoreCase))
        {
            result.Warnings.Add("File does not have .intunewin extension");
        }

        try
        {
            _logger.LogInformation("Validating package: {Path}", packagePath);

            // .intunewin files are ZIP archives
            using var archive = ZipFile.OpenRead(packagePath);

            // Check for required entries
            var hasDetectionXml = false;
            var hasContentsFolder = false;
            var hasEncryptedContent = false;

            foreach (var entry in archive.Entries)
            {
                _logger.LogDebug("Found entry: {Name}", entry.FullName);

                if (entry.FullName.Equals("IntuneWinPackage/Metadata/Detection.xml", 
                    StringComparison.OrdinalIgnoreCase))
                {
                    hasDetectionXml = true;
                    result.Metadata = await ExtractMetadataAsync(entry, cancellationToken);
                }

                if (entry.FullName.StartsWith("IntuneWinPackage/Contents/", 
                    StringComparison.OrdinalIgnoreCase))
                {
                    hasContentsFolder = true;
                    if (entry.FullName.EndsWith(".intunewin", StringComparison.OrdinalIgnoreCase))
                    {
                        hasEncryptedContent = true;
                    }
                }
            }

            // Validate structure
            if (!hasDetectionXml)
            {
                result.Errors.Add("Missing Detection.xml metadata file");
            }

            if (!hasContentsFolder)
            {
                result.Errors.Add("Missing Contents folder");
            }

            if (!hasEncryptedContent)
            {
                result.Warnings.Add("No encrypted content file found in Contents folder");
            }

            // Validate metadata
            if (result.Metadata != null)
            {
                ValidateMetadata(result.Metadata, result);
            }

            // Check file size
            var fileInfo = new FileInfo(packagePath);
            if (fileInfo.Length > 8L * 1024 * 1024 * 1024) // 8 GB
            {
                result.Errors.Add("Package exceeds 8 GB maximum size for Intune");
            }
            else if (fileInfo.Length > 2L * 1024 * 1024 * 1024) // 2 GB
            {
                result.Warnings.Add("Large package (>2GB) may take longer to upload");
            }

            result.IsValid = result.Errors.Count == 0;

            _logger.LogInformation("Validation complete. Valid: {IsValid}, Errors: {Errors}, Warnings: {Warnings}",
                result.IsValid, result.Errors.Count, result.Warnings.Count);
        }
        catch (InvalidDataException ex)
        {
            result.Errors.Add($"Invalid package format: {ex.Message}");
            _logger.LogError(ex, "Package validation failed - invalid format");
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Validation error: {ex.Message}");
            _logger.LogError(ex, "Package validation failed");
        }

        return result;
    }

    private async Task<IntunewinMetadata?> ExtractMetadataAsync(
        ZipArchiveEntry entry, 
        CancellationToken cancellationToken)
    {
        try
        {
            using var stream = entry.Open();
            using var reader = new StreamReader(stream);
            var xml = await reader.ReadToEndAsync(cancellationToken);

            // Parse the Detection.xml
            var metadata = new IntunewinMetadata();

            // Simple XML parsing (could use XDocument for more robustness)
            metadata.FileName = ExtractXmlValue(xml, "FileName");
            metadata.SetupFile = ExtractXmlValue(xml, "SetupFile");
            metadata.EncryptionKey = ExtractXmlValue(xml, "EncryptionKey");
            metadata.MacKey = ExtractXmlValue(xml, "MacKey");
            metadata.InitializationVector = ExtractXmlValue(xml, "InitializationVector");
            metadata.Mac = ExtractXmlValue(xml, "Mac");
            metadata.ProfileIdentifier = ExtractXmlValue(xml, "ProfileIdentifier");
            metadata.FileDigest = ExtractXmlValue(xml, "FileDigest");
            metadata.FileDigestAlgorithm = ExtractXmlValue(xml, "FileDigestAlgorithm");

            var sizeStr = ExtractXmlValue(xml, "UnencryptedContentSize");
            if (long.TryParse(sizeStr, out var size))
            {
                metadata.UnencryptedContentSize = size;
            }

            return metadata;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not extract metadata from Detection.xml");
            return null;
        }
    }

    private static string? ExtractXmlValue(string xml, string elementName)
    {
        var startTag = $"<{elementName}>";
        var endTag = $"</{elementName}>";

        var startIndex = xml.IndexOf(startTag, StringComparison.OrdinalIgnoreCase);
        if (startIndex < 0)
            return null;

        startIndex += startTag.Length;

        var endIndex = xml.IndexOf(endTag, startIndex, StringComparison.OrdinalIgnoreCase);
        if (endIndex < 0)
            return null;

        return xml.Substring(startIndex, endIndex - startIndex).Trim();
    }

    private void ValidateMetadata(IntunewinMetadata metadata, PackageValidationResult result)
    {
        if (string.IsNullOrEmpty(metadata.FileName))
        {
            result.Warnings.Add("Metadata missing FileName");
        }

        if (string.IsNullOrEmpty(metadata.SetupFile))
        {
            result.Warnings.Add("Metadata missing SetupFile");
        }

        if (string.IsNullOrEmpty(metadata.EncryptionKey))
        {
            result.Warnings.Add("Metadata missing EncryptionKey - package may not upload correctly");
        }

        if (metadata.UnencryptedContentSize <= 0)
        {
            result.Warnings.Add("Metadata has invalid UnencryptedContentSize");
        }
    }

    /// <summary>
    /// Quick check if a file appears to be a valid .intunewin package
    /// </summary>
    public bool QuickValidate(string packagePath)
    {
        if (!File.Exists(packagePath))
            return false;

        try
        {
            using var archive = ZipFile.OpenRead(packagePath);
            return archive.Entries.Any(e => 
                e.FullName.Equals("IntuneWinPackage/Metadata/Detection.xml", 
                    StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }
}
