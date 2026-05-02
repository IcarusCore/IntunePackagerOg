using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IntunePackager.Core.Database.Models;

/// <summary>
/// Tracks versions of a packaged application.
/// Each time you re-package an app, a new version record is created.
/// </summary>
public class AppVersion
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>
    /// Foreign key to the parent application
    /// </summary>
    [Required]
    public int PackagedAppId { get; set; }

    /// <summary>
    /// Version string (e.g., "1.0.0", "22.04.1")
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// Path to the generated .intunewin file
    /// </summary>
    [Required]
    [MaxLength(1024)]
    public string IntunewinPath { get; set; } = string.Empty;

    /// <summary>
    /// SHA256 hash of the .intunewin file
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string IntunewinHash { get; set; } = string.Empty;

    /// <summary>
    /// Size of the .intunewin file in bytes
    /// </summary>
    public long IntunewinSize { get; set; }

    /// <summary>
    /// Size of the original source folder in bytes (before packaging)
    /// </summary>
    public long SourceFolderSize { get; set; }

    /// <summary>
    /// Compression ratio achieved (SourceFolderSize / IntunewinSize)
    /// </summary>
    public double CompressionRatio { get; set; }

    /// <summary>
    /// Time taken to package in milliseconds
    /// </summary>
    public long PackagingTimeMs { get; set; }

    /// <summary>
    /// Whether packaging was successful
    /// </summary>
    public bool PackagingSucceeded { get; set; }

    /// <summary>
    /// Error message if packaging failed
    /// </summary>
    [MaxLength(4096)]
    public string? PackagingError { get; set; }

    /// <summary>
    /// JSON-serialized list of files included in the package
    /// </summary>
    public string? IncludedFilesJson { get; set; }

    /// <summary>
    /// JSON-serialized list of files excluded from the package
    /// </summary>
    public string? ExcludedFilesJson { get; set; }

    /// <summary>
    /// Output from IntuneWinAppUtil during packaging
    /// </summary>
    public string? PackagingLog { get; set; }

    /// <summary>
    /// Whether this version has been uploaded to Intune
    /// </summary>
    public bool UploadedToIntune { get; set; }

    /// <summary>
    /// Date/time uploaded to Intune (if applicable)
    /// </summary>
    public DateTime? UploadedAt { get; set; }

    /// <summary>
    /// Whether this is the current/active version
    /// </summary>
    public bool IsCurrent { get; set; }

    /// <summary>
    /// ID of the previous version (for supersedence)
    /// </summary>
    public int? PreviousVersionId { get; set; }

    /// <summary>
    /// Date/time this version was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Notes specific to this version
    /// </summary>
    [MaxLength(4096)]
    public string? ReleaseNotes { get; set; }

    // Navigation properties
    [ForeignKey(nameof(PackagedAppId))]
    public virtual PackagedApp? PackagedApp { get; set; }

    [ForeignKey(nameof(PreviousVersionId))]
    public virtual AppVersion? PreviousVersion { get; set; }
}
