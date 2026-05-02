using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IntunePackager.Core.Database.Models;

/// <summary>
/// Represents a reusable template for common application configurations.
/// Templates store default settings for apps like Chrome, Firefox, 7-Zip, etc.
/// </summary>
public class AppTemplate
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>
    /// Template name (e.g., "Google Chrome", "Mozilla Firefox")
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Template description
    /// </summary>
    [MaxLength(2048)]
    public string? Description { get; set; }

    /// <summary>
    /// Publisher name
    /// </summary>
    [MaxLength(256)]
    public string? Publisher { get; set; }

    /// <summary>
    /// Category (e.g., "Browser", "Utility", "Development")
    /// </summary>
    [MaxLength(64)]
    public string? Category { get; set; }

    /// <summary>
    /// Expected installer type
    /// </summary>
    [MaxLength(64)]
    public string? ExpectedInstallerType { get; set; }

    /// <summary>
    /// Patterns to match source filenames (comma-separated, supports wildcards)
    /// </summary>
    [MaxLength(1024)]
    public string? SourceFilePatterns { get; set; }

    /// <summary>
    /// Default silent install command line
    /// </summary>
    [MaxLength(2048)]
    public string? DefaultInstallCommandLine { get; set; }

    /// <summary>
    /// Default silent uninstall command line
    /// </summary>
    [MaxLength(2048)]
    public string? DefaultUninstallCommandLine { get; set; }

    /// <summary>
    /// Expected default install location
    /// </summary>
    [MaxLength(512)]
    public string? ExpectedInstallLocation { get; set; }

    /// <summary>
    /// Registry paths to check for detection (JSON array)
    /// </summary>
    public string? DetectionRegistryPathsJson { get; set; }

    /// <summary>
    /// File paths to check for detection (JSON array)
    /// </summary>
    public string? DetectionFilePathsJson { get; set; }

    /// <summary>
    /// Default detection script content
    /// </summary>
    public string? DefaultDetectionScript { get; set; }

    /// <summary>
    /// Default pre-install script content
    /// </summary>
    public string? DefaultPreInstallScript { get; set; }

    /// <summary>
    /// Default post-install script content
    /// </summary>
    public string? DefaultPostInstallScript { get; set; }

    /// <summary>
    /// Whether this is a built-in template
    /// </summary>
    public bool IsBuiltIn { get; set; }

    /// <summary>
    /// Whether this template is active/usable
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Icon for the template (Base64 encoded)
    /// </summary>
    public string? IconBase64 { get; set; }

    /// <summary>
    /// URL for documentation or reference
    /// </summary>
    [MaxLength(1024)]
    public string? DocumentationUrl { get; set; }

    /// <summary>
    /// Notes about packaging this application
    /// </summary>
    [MaxLength(4096)]
    public string? PackagingNotes { get; set; }

    /// <summary>
    /// Tags for categorization (comma-separated)
    /// </summary>
    [MaxLength(512)]
    public string? Tags { get; set; }

    /// <summary>
    /// Date/time the template was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Date/time the template was last modified
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual ICollection<PackagedApp> PackagedApps { get; set; } = new List<PackagedApp>();
}
