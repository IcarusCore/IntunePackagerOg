using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Settings;

namespace IntunePackager.Core.Audit;

public interface IAuditLogger
{
    Task LogAsync(
        AuditOperationType operationType,
        string description,
        string? entityType = null,
        int? entityId = null,
        string? entityName = null,
        bool isSuccess = true,
        string? errorMessage = null,
        long? durationMs = null,
        string? detailsJson = null,
        CancellationToken cancellationToken = default);

    Task<List<AuditLog>> GetRecentAsync(int take = 100, CancellationToken cancellationToken = default);

    Task<List<AuditLog>> SearchAsync(
        string? entityType = null,
        AuditOperationType? operationType = null,
        DateTime? since = null,
        int take = 200,
        CancellationToken cancellationToken = default);
}

public class AuditLogger : IAuditLogger
{
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;
    private readonly ISettingsService _settings;
    private readonly ILogger<AuditLogger> _logger;

    public AuditLogger(
        IDbContextFactory<PackageDbContext> contextFactory,
        ISettingsService settings,
        ILogger<AuditLogger> logger)
    {
        _contextFactory = contextFactory;
        _settings = settings;
        _logger = logger;
    }

    public async Task LogAsync(
        AuditOperationType operationType,
        string description,
        string? entityType = null,
        int? entityId = null,
        string? entityName = null,
        bool isSuccess = true,
        string? errorMessage = null,
        long? durationMs = null,
        string? detailsJson = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var enabled = await _settings.GetBoolAsync(SettingKeys.EnableAuditLogging, defaultValue: true, cancellationToken);
            if (!enabled) return;

            await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
            context.AuditLogs.Add(new AuditLog
            {
                OperationType = operationType,
                Description = description,
                EntityType = entityType,
                EntityId = entityId,
                EntityName = entityName,
                IsSuccess = isSuccess,
                ErrorMessage = errorMessage,
                DurationMs = durationMs,
                DetailsJson = detailsJson,
                Username = Environment.UserName,
                ComputerName = Environment.MachineName,
                Timestamp = DateTime.UtcNow,
            });
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write audit log entry: {Op} {Description}", operationType, description);
        }
    }

    public async Task<List<AuditLog>> GetRecentAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AuditLogs
            .OrderByDescending(a => a.Timestamp)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AuditLog>> SearchAsync(
        string? entityType = null,
        AuditOperationType? operationType = null,
        DateTime? since = null,
        int take = 200,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<AuditLog> query = context.AuditLogs;

        if (entityType != null) query = query.Where(a => a.EntityType == entityType);
        if (operationType != null) query = query.Where(a => a.OperationType == operationType);
        if (since != null) query = query.Where(a => a.Timestamp >= since);

        return await query
            .OrderByDescending(a => a.Timestamp)
            .Take(take)
            .ToListAsync(cancellationToken);
    }
}
