using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IntunePackager.Core.Database.Models;

/// <summary>
/// Represents a packaged application in the database.
/// Tracks metadata, versions, and related detection rules.
/// </summary>
public class PackagedApp
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>
    /// Display name of the application
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Software publisher/vendor
    /// </summary>
    [MaxLength(256)]
    public string? Publisher { get; set; }

    /// <summary>
    /// Application description
    /// </summary>
    [MaxLength(2048)]
    public string? Description { get; set; }

    /// <summary>
    /// Type of installer (MSI, EXE-InnoSetup, EXE-NSIS, etc.)
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string InstallerType { get; set; } = string.Empty;

    /// <summary>
    /// Original source installer filename
    /// </summary>
    [Required]
    [MaxLength(512)]
    public string SourceFileName { get; set; } = string.Empty;

    /// <summary>
    /// Full path to the source installer (for reference)
    /// </summary>
    [MaxLength(1024)]
    public string? SourceFilePath { get; set; }

    /// <summary>
    /// SHA256 hash of the original installer
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string SourceFileHash { get; set; } = string.Empty;

    /// <summary>
    /// Size of the original installer in bytes
    /// </summary>
    public long SourceFileSize { get; set; }

    /// <summary>
    /// Silent install command line
    /// </summary>
    [MaxLength(2048)]
    public string? InstallCommandLine { get; set; }

    /// <summary>
    /// Silent uninstall command line
    /// </summary>
    [MaxLength(2048)]
    public string? UninstallCommandLine { get; set; }

    /// <summary>
    /// MSI Product Code (GUID) if applicable
    /// </summary>
    [MaxLength(64)]
    public string? MsiProductCode { get; set; }

    /// <summary>
    /// MSI Upgrade Code (GUID) if applicable
    /// </summary>
    [MaxLength(64)]
    public string? MsiUpgradeCode { get; set; }

    /// <summary>
    /// Default install location extracted from installer
    /// </summary>
    [MaxLength(512)]
    public string? DefaultInstallLocation { get; set; }

    /// <summary>
    /// Whether the installer is Authenticode signed
    /// </summary>
    public bool IsSignedInstaller { get; set; }

    /// <summary>
    /// Authenticode signature subject (signer name)
    /// </summary>
    [MaxLength(512)]
    public string? SignatureSubject { get; set; }

    /// <summary>
    /// Template ID if created from a template
    /// </summary>
    public int? TemplateId { get; set; }

    /// <summary>
    /// Date/time the app was first added
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Date/time the app was last modified
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Notes or comments about the package
    /// </summary>
    [MaxLength(4096)]
    public string? Notes { get; set; }

    /// <summary>
    /// Tags for categorization (comma-separated)
    /// </summary>
    [MaxLength(512)]
    public string? Tags { get; set; }

    // Navigation properties
    public virtual ICollection<AppVersion> Versions { get; set; } = new List<AppVersion>();
    public virtual ICollection<DetectionRule> DetectionRules { get; set; } = new List<DetectionRule>();
    public virtual ICollection<InstallScript> InstallScripts { get; set; } = new List<InstallScript>();
    public virtual AppTemplate? Template { get; set; }
}
