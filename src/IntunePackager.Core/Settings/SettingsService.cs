using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.Core.Settings;

/// <summary>
/// Persisted application settings backed by the AppSettings table.
/// </summary>
public interface ISettingsService
{
    Task<string?> GetStringAsync(string key, string? defaultValue = null, CancellationToken cancellationToken = default);
    Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken = default);
    Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken = default);
    Task SetAsync(string key, string? value, string? category = null, CancellationToken cancellationToken = default);
    Task SetBoolAsync(string key, bool value, string? category = null, CancellationToken cancellationToken = default);
    Task SetIntAsync(string key, int value, string? category = null, CancellationToken cancellationToken = default);
    event EventHandler<string>? SettingChanged;
}

public class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;
    private readonly ILogger<SettingsService> _logger;

    public event EventHandler<string>? SettingChanged;

    public SettingsService(
        IDbContextFactory<PackageDbContext> contextFactory,
        ILogger<SettingsService> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    public async Task<string?> GetStringAsync(string key, string? defaultValue = null, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var setting = await context.Settings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        return setting?.Value ?? defaultValue;
    }

    public async Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken = default)
    {
        var raw = await GetStringAsync(key, null, cancellationToken);
        return raw is null ? defaultValue : bool.TryParse(raw, out var b) ? b : defaultValue;
    }

    public async Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken = default)
    {
        var raw = await GetStringAsync(key, null, cancellationToken);
        return raw is null ? defaultValue : int.TryParse(raw, out var i) ? i : defaultValue;
    }

    public async Task SetAsync(string key, string? value, string? category = null, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await context.Settings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);

        if (existing == null)
        {
            context.Settings.Add(new AppSettings
            {
                Key = key,
                Value = value,
                Category = category,
                ValueType = "string",
                UpdatedAt = DateTime.UtcNow,
            });
        }
        else
        {
            existing.Value = value;
            if (category != null) existing.Category = category;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await context.SaveChangesAsync(cancellationToken);
        _logger.LogDebug("Setting saved: {Key}", key);
        SettingChanged?.Invoke(this, key);
    }

    public Task SetBoolAsync(string key, bool value, string? category = null, CancellationToken cancellationToken = default) =>
        SetAsync(key, value.ToString(), category, cancellationToken);

    public Task SetIntAsync(string key, int value, string? category = null, CancellationToken cancellationToken = default) =>
        SetAsync(key, value.ToString(), category, cancellationToken);
}
