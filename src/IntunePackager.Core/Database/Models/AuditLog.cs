using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IntunePackager.Core.Database.Models;

/// <summary>
/// Types of auditable operations
/// </summary>
public enum AuditOperationType
{
    PackageCreated,
    PackageDeleted,
    PackageUpdated,
    VersionCreated,
    DetectionRuleCreated,
    DetectionRuleModified,
    DetectionRuleDeleted,
    ScriptCreated,
    ScriptModified,
    ScriptDeleted,
    TemplateCreated,
    TemplateModified,
    TemplateDeleted,
    SettingsChanged,
    ExportPerformed,
    ImportPerformed,
    ValidationPerformed,
    AnalysisPerformed
}

/// <summary>
/// Audit log for tracking all operations.
/// Useful for compliance and troubleshooting.
/// </summary>
public class AuditLog
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>
    /// Type of operation performed
    /// </summary>
    [Required]
    public AuditOperationType OperationType { get; set; }

    /// <summary>
    /// Human-readable description of the operation
    /// </summary>
    [Required]
    [MaxLength(1024)]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// ID of the affected entity (if applicable)
    /// </summary>
    public int? EntityId { get; set; }

    /// <summary>
    /// Type name of the affected entity
    /// </summary>
    [MaxLength(128)]
    public string? EntityType { get; set; }

    /// <summary>
    /// Name of the affected entity (for display)
    /// </summary>
    [MaxLength(256)]
    public string? EntityName { get; set; }

    /// <summary>
    /// JSON-serialized details of what changed
    /// </summary>
    public string? DetailsJson { get; set; }

    /// <summary>
    /// Windows username who performed the operation
    /// </summary>
    [MaxLength(256)]
    public string? Username { get; set; }

    /// <summary>
    /// Computer name where the operation was performed
    /// </summary>
    [MaxLength(256)]
    public string? ComputerName { get; set; }

    /// <summary>
    /// Whether the operation was successful
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// Error message if the operation failed
    /// </summary>
    [MaxLength(4096)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Duration of the operation in milliseconds
    /// </summary>
    public long? DurationMs { get; set; }

    /// <summary>
    /// Date/time of the operation
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
