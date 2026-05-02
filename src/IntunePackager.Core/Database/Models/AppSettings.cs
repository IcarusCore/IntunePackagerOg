using System.ComponentModel.DataAnnotations;

namespace IntunePackager.Core.Database.Models;

/// <summary>
/// Application settings stored in the database (key-value).
/// </summary>
public class AppSettings
{
    [Key]
    [MaxLength(128)]
    public string Key { get; set; } = string.Empty;

    public string? Value { get; set; }

    [MaxLength(64)]
    public string ValueType { get; set; } = "string";

    [MaxLength(64)]
    public string? Category { get; set; }

    [MaxLength(512)]
    public string? Description { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
