namespace IntunePackager.Core.Packaging;

/// <summary>
/// Result of a packaging operation
/// </summary>
public class PackagingResult
{
    public bool Success { get; set; }
    public string? OutputPath { get; set; }
    public string? ErrorMessage { get; set; }
    public string Log { get; set; } = string.Empty;
    public long PackagingTimeMs { get; set; }
    public long SourceFolderSize { get; set; }
    public long OutputFileSize { get; set; }
    public double CompressionRatio { get; set; }
    public string? OutputFileHash { get; set; }
    public List<string> IncludedFiles { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Configuration for a packaging operation
/// </summary>
public class PackagingConfig
{
    public required string SourceFolder { get; set; }
    public required string SetupFile { get; set; }
    public required string OutputFolder { get; set; }
    public string? CatalogFolder { get; set; }
    public bool QuietMode { get; set; } = true;
}

/// <summary>
/// Event args for packaging progress updates
/// </summary>
public class PackagingProgressEventArgs : EventArgs
{
    public string Message { get; }
    public int? PercentComplete { get; }

    public PackagingProgressEventArgs(string message, int? percentComplete = null)
    {
        Message = message;
        PercentComplete = percentComplete;
    }
}
