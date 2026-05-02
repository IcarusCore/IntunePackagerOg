using Microsoft.EntityFrameworkCore;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.Core.Database;

/// <summary>
/// Entity Framework Core database context for the Intune Packager application.
/// Uses SQLite for portable, zero-configuration storage.
/// </summary>
public class PackageDbContext : DbContext
{
    public DbSet<PackagedApp> PackagedApps => Set<PackagedApp>();
    public DbSet<AppVersion> AppVersions => Set<AppVersion>();
    public DbSet<DetectionRule> DetectionRules => Set<DetectionRule>();
    public DbSet<InstallScript> InstallScripts => Set<InstallScript>();
    public DbSet<AppTemplate> AppTemplates => Set<AppTemplate>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();

    public PackageDbContext(DbContextOptions<PackageDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// Default location for the SQLite database.
    /// </summary>
    public static string DefaultDatabasePath
    {
        get
        {
            var appDataPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IntunePackager");
            Directory.CreateDirectory(appDataPath);
            return Path.Combine(appDataPath, "packages.db");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PackagedApp>(entity =>
        {
            entity.HasIndex(e => e.Name);
            entity.HasIndex(e => e.Publisher);
            entity.HasIndex(e => e.MsiProductCode);
            entity.HasIndex(e => e.SourceFileHash);
            entity.HasIndex(e => e.CreatedAt);

            entity.HasMany(e => e.Versions)
                .WithOne(v => v.PackagedApp)
                .HasForeignKey(v => v.PackagedAppId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.DetectionRules)
                .WithOne(d => d.PackagedApp)
                .HasForeignKey(d => d.PackagedAppId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.InstallScripts)
                .WithOne(s => s.PackagedApp)
                .HasForeignKey(s => s.PackagedAppId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Template)
                .WithMany(t => t.PackagedApps)
                .HasForeignKey(e => e.TemplateId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AppVersion>(entity =>
        {
            entity.HasIndex(e => e.Version);
            entity.HasIndex(e => e.IntunewinHash);
            entity.HasIndex(e => e.IsCurrent);
            entity.HasIndex(e => e.CreatedAt);

            entity.HasOne(e => e.PreviousVersion)
                .WithMany()
                .HasForeignKey(e => e.PreviousVersionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DetectionRule>(entity =>
        {
            entity.HasIndex(e => e.RuleType);
            entity.HasIndex(e => e.IsPrimary);
        });

        modelBuilder.Entity<InstallScript>(entity =>
        {
            entity.HasIndex(e => e.ScriptType);
            entity.HasIndex(e => e.IsEnabled);
        });

        modelBuilder.Entity<AppTemplate>(entity =>
        {
            entity.HasIndex(e => e.Name);
            entity.HasIndex(e => e.Category);
            entity.HasIndex(e => e.IsBuiltIn);
            entity.HasIndex(e => e.IsActive);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(e => e.OperationType);
            entity.HasIndex(e => e.EntityType);
            entity.HasIndex(e => e.Timestamp);
            entity.HasIndex(e => e.IsSuccess);
        });

        modelBuilder.Entity<AppSettings>(entity =>
        {
            entity.HasIndex(e => e.Category);
        });
    }

    /// <summary>
    /// Ensure database exists, create schema, and seed built-in templates if missing.
    /// Non-destructive: errors propagate to the caller instead of triggering a delete.
    /// </summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await Database.EnsureCreatedAsync(cancellationToken);
        await TemplateSeeder.EnsureBuiltInTemplatesAsync(this, cancellationToken);
    }
}
