using Microsoft.Extensions.Logging;

namespace IntunePackager.Core.Security;

/// <summary>
/// Validates file paths to prevent path traversal and unsafe file operations.
/// </summary>
public class PathValidator
{
    private readonly ILogger<PathValidator> _logger;

    private static readonly char[] InvalidPathChars = Path.GetInvalidPathChars()
        .Concat(new[] { '*', '?', '"', '<', '>', '|' })
        .Distinct()
        .ToArray();

    public PathValidator(ILogger<PathValidator> logger)
    {
        _logger = logger;
    }

    public PathValidationResult ValidatePath(string path, bool mustExist = false)
    {
        var result = new PathValidationResult { OriginalPath = path };

        if (string.IsNullOrWhiteSpace(path))
        {
            result.Error = "Path is empty or whitespace";
            return result;
        }

        if (path.IndexOfAny(InvalidPathChars) >= 0)
        {
            result.Error = "Path contains invalid characters";
            return result;
        }

        if (HasPathTraversal(path))
        {
            result.Error = "Path contains traversal segments (..)";
            _logger.LogWarning("Path traversal pattern detected: {Path}", path);
            return result;
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            result.NormalizedPath = fullPath;

            if (HasPathTraversal(fullPath))
            {
                result.Error = "Path traversal detected after normalization";
                _logger.LogWarning("Path traversal post-normalization: {Original} -> {Normalized}", path, fullPath);
                return result;
            }

            if (mustExist && !File.Exists(fullPath) && !Directory.Exists(fullPath))
            {
                result.Error = "Path does not exist";
                return result;
            }

            result.IsValid = true;
        }
        catch (Exception ex)
        {
            result.Error = $"Path validation error: {ex.Message}";
            _logger.LogError(ex, "Error validating path: {Path}", path);
        }

        return result;
    }

    public string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "unnamed";

        fileName = Path.GetFileName(fileName);

        var invalidChars = Path.GetInvalidFileNameChars();
        foreach (var c in invalidChars)
            fileName = fileName.Replace(c, '_');

        fileName = fileName.Replace("..", "_");

        const int maxLength = 200;
        if (fileName.Length > maxLength)
        {
            var extension = Path.GetExtension(fileName);
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            nameWithoutExt = nameWithoutExt.Substring(0, maxLength - extension.Length);
            fileName = nameWithoutExt + extension;
        }

        var reservedNames = new[]
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        var nameUpper = Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant();
        if (reservedNames.Contains(nameUpper))
            fileName = "_" + fileName;

        return fileName;
    }

    public bool EnsureDirectoryExists(string path, out string? error)
    {
        error = null;

        var validation = ValidatePath(path);
        if (!validation.IsValid)
        {
            error = validation.Error;
            return false;
        }

        try
        {
            if (!Directory.Exists(validation.NormalizedPath))
                Directory.CreateDirectory(validation.NormalizedPath!);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            _logger.LogError(ex, "Error creating directory: {Path}", path);
            return false;
        }
    }

    private static bool HasPathTraversal(string path)
    {
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        var segments = path.Split(separators, StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(s => s == "..");
    }
}

public class PathValidationResult
{
    public string? OriginalPath { get; set; }
    public string? NormalizedPath { get; set; }
    public bool IsValid { get; set; }
    public string? Error { get; set; }
}
