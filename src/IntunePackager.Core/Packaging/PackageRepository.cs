using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Audit;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.Core.Packaging;

/// <summary>
/// Repository for packaged apps, versions, detection rules, and install scripts.
/// Provides higher-level operations than the raw DbContext and emits audit log entries.
/// </summary>
public class PackageRepository
{
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;
    private readonly IAuditLogger _audit;
    private readonly ILogger<PackageRepository> _logger;

    public PackageRepository(
        IDbContextFactory<PackageDbContext> contextFactory,
        IAuditLogger audit,
        ILogger<PackageRepository> logger)
    {
        _contextFactory = contextFactory;
        _audit = audit;
        _logger = logger;
    }

    public async Task<PackagedApp> CreatePackageAsync(
        PackagedApp app,
        AppVersion version,
        IEnumerable<DetectionRule> detectionRules,
        IEnumerable<InstallScript>? installScripts = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        version.PackagedAppId = 0; // EF will fill from FK
        version.PackagedApp = app;
        app.Versions.Add(version);

        foreach (var rule in detectionRules)
        {
            rule.PackagedAppId = 0;
            rule.PackagedApp = app;
            app.DetectionRules.Add(rule);
        }

        if (installScripts != null)
        {
            foreach (var script in installScripts)
            {
                script.PackagedAppId = 0;
                script.PackagedApp = app;
                app.InstallScripts.Add(script);
            }
        }

        context.PackagedApps.Add(app);
        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(
            AuditOperationType.PackageCreated,
            $"Created package '{app.Name}' v{version.Version}",
            entityType: nameof(PackagedApp),
            entityId: app.Id,
            entityName: app.Name,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Saved package: {Name} v{Version}", app.Name, version.Version);
        return app;
    }

    public async Task<List<PackagedApp>> GetRecentAsync(int take = 50, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.PackagedApps
            .OrderByDescending(p => p.UpdatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PackagedApp>> SearchAsync(string query, int take = 100, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(query))
        {
            return await context.PackagedApps
                .OrderByDescending(p => p.UpdatedAt)
                .Take(take)
                .ToListAsync(cancellationToken);
        }

        var pattern = $"%{query.Trim()}%";
        return await context.PackagedApps
            .Where(p =>
                EF.Functions.Like(p.Name, pattern) ||
                (p.Publisher != null && EF.Functions.Like(p.Publisher, pattern)) ||
                EF.Functions.Like(p.SourceFileName, pattern) ||
                (p.MsiProductCode != null && EF.Functions.Like(p.MsiProductCode, pattern)))
            .OrderByDescending(p => p.UpdatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<PackagedApp?> GetWithDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.PackagedApps
            .Include(p => p.Versions)
            .Include(p => p.DetectionRules)
            .Include(p => p.InstallScripts)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<List<AppVersion>> GetVersionsAsync(int packagedAppId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AppVersions
            .Where(v => v.PackagedAppId == packagedAppId)
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(int packagedAppId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var app = await context.PackagedApps.FindAsync(new object[] { packagedAppId }, cancellationToken);
        if (app == null) return false;

        var name = app.Name;
        context.PackagedApps.Remove(app);
        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(
            AuditOperationType.PackageDeleted,
            $"Deleted package '{name}'",
            entityType: nameof(PackagedApp),
            entityId: packagedAppId,
            entityName: name,
            cancellationToken: cancellationToken);

        return true;
    }

    public async Task SaveInstallScriptAsync(InstallScript script, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        if (script.Id == 0)
        {
            script.CreatedAt = DateTime.UtcNow;
            script.UpdatedAt = DateTime.UtcNow;
            context.InstallScripts.Add(script);
            await context.SaveChangesAsync(cancellationToken);
            await _audit.LogAsync(AuditOperationType.ScriptCreated,
                $"Created {script.ScriptType} script '{script.Name}'",
                entityType: nameof(InstallScript), entityId: script.Id, entityName: script.Name,
                cancellationToken: cancellationToken);
        }
        else
        {
            script.UpdatedAt = DateTime.UtcNow;
            context.InstallScripts.Update(script);
            await context.SaveChangesAsync(cancellationToken);
            await _audit.LogAsync(AuditOperationType.ScriptModified,
                $"Updated {script.ScriptType} script '{script.Name}'",
                entityType: nameof(InstallScript), entityId: script.Id, entityName: script.Name,
                cancellationToken: cancellationToken);
        }
    }

    public async Task DeleteInstallScriptAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var script = await context.InstallScripts.FindAsync(new object[] { id }, cancellationToken);
        if (script == null) return;
        context.InstallScripts.Remove(script);
        await context.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(AuditOperationType.ScriptDeleted,
            $"Deleted {script.ScriptType} script '{script.Name}'",
            entityType: nameof(InstallScript), entityId: id, entityName: script.Name,
            cancellationToken: cancellationToken);
    }
}
