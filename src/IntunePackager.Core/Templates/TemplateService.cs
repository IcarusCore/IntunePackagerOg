using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Audit;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.Core.Templates;

public class TemplateService
{
    private readonly ILogger<TemplateService> _logger;
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;
    private readonly IAuditLogger _audit;

    private static readonly JsonSerializerOptions ExportOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly JsonSerializerOptions ImportOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public TemplateService(
        ILogger<TemplateService> logger,
        IDbContextFactory<PackageDbContext> contextFactory,
        IAuditLogger audit)
    {
        _logger = logger;
        _contextFactory = contextFactory;
        _audit = audit;
    }

    public async Task<List<AppTemplate>> GetAllTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AppTemplates
            .Where(t => t.IsActive)
            .OrderBy(t => t.Category)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AppTemplate>> GetTemplatesByCategoryAsync(
        string category,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AppTemplates
            .Where(t => t.IsActive && t.Category == category)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<AppTemplate?> GetTemplateByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AppTemplates.FindAsync(new object[] { id }, cancellationToken);
    }

    public async Task<AppTemplate?> FindMatchingTemplateAsync(
        string installerFileName,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var templates = await context.AppTemplates
            .Where(t => t.IsActive && !string.IsNullOrEmpty(t.SourceFilePatterns))
            .ToListAsync(cancellationToken);

        foreach (var template in templates)
        {
            if (MatchesPattern(installerFileName, template.SourceFilePatterns!))
            {
                _logger.LogInformation("Found matching template: {TemplateName} for {FileName}",
                    template.Name, installerFileName);
                return template;
            }
        }

        return null;
    }

    public async Task<AppTemplate> CreateTemplateAsync(AppTemplate template, CancellationToken cancellationToken = default)
    {
        template.Id = 0;
        template.CreatedAt = DateTime.UtcNow;
        template.UpdatedAt = DateTime.UtcNow;
        template.IsBuiltIn = false;

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.AppTemplates.Add(template);
        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(AuditOperationType.TemplateCreated,
            $"Created template '{template.Name}'",
            entityType: nameof(AppTemplate),
            entityId: template.Id,
            entityName: template.Name,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Created template: {Name}", template.Name);
        return template;
    }

    public async Task<AppTemplate> UpdateTemplateAsync(AppTemplate template, CancellationToken cancellationToken = default)
    {
        template.UpdatedAt = DateTime.UtcNow;

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.AppTemplates.Update(template);
        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(AuditOperationType.TemplateModified,
            $"Updated template '{template.Name}'",
            entityType: nameof(AppTemplate),
            entityId: template.Id,
            entityName: template.Name,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Updated template: {Name}", template.Name);
        return template;
    }

    public async Task<bool> DeleteTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var template = await context.AppTemplates.FindAsync(new object[] { id }, cancellationToken);

        if (template == null) return false;

        if (template.IsBuiltIn)
        {
            _logger.LogWarning("Cannot delete built-in template: {Name}", template.Name);
            return false;
        }

        context.AppTemplates.Remove(template);
        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(AuditOperationType.TemplateDeleted,
            $"Deleted template '{template.Name}'",
            entityType: nameof(AppTemplate),
            entityId: id,
            entityName: template.Name,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Deleted template: {Name}", template.Name);
        return true;
    }

    public async Task<string> ExportTemplatesAsync(
        IEnumerable<int>? templateIds = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<AppTemplate> query = context.AppTemplates;

        if (templateIds != null)
        {
            var idList = templateIds.ToList();
            if (idList.Count > 0)
                query = query.Where(t => idList.Contains(t.Id));
        }

        var templates = await query.ToListAsync(cancellationToken);
        await _audit.LogAsync(AuditOperationType.ExportPerformed,
            $"Exported {templates.Count} templates",
            entityType: nameof(AppTemplate),
            cancellationToken: cancellationToken);

        return JsonSerializer.Serialize(templates, ExportOptions);
    }

    public async Task<int> ImportTemplatesAsync(string json, CancellationToken cancellationToken = default)
    {
        var templates = JsonSerializer.Deserialize<List<AppTemplate>>(json, ImportOptions);

        if (templates == null || templates.Count == 0)
            return 0;

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        int imported = 0;
        foreach (var template in templates)
        {
            var existing = await context.AppTemplates
                .FirstOrDefaultAsync(t => t.Name == template.Name, cancellationToken);

            if (existing == null)
            {
                template.Id = 0;
                template.CreatedAt = DateTime.UtcNow;
                template.UpdatedAt = DateTime.UtcNow;
                template.IsBuiltIn = false;

                context.AppTemplates.Add(template);
                imported++;
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(AuditOperationType.ImportPerformed,
            $"Imported {imported} templates",
            entityType: nameof(AppTemplate),
            cancellationToken: cancellationToken);

        _logger.LogInformation("Imported {Count} templates", imported);
        return imported;
    }

    public async Task<List<string>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.AppTemplates
            .Where(t => t.IsActive && !string.IsNullOrEmpty(t.Category))
            .Select(t => t.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);
    }

    public List<string> ParseDetectionFilePaths(string? json) => ParseStringList(json);
    public List<string> ParseDetectionRegistryPaths(string? json) => ParseStringList(json);

    private static List<string> ParseStringList(string? json)
    {
        if (string.IsNullOrEmpty(json)) return new List<string>();
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>(); }
        catch { return new List<string>(); }
    }

    private static bool MatchesPattern(string fileName, string patterns)
    {
        var patternList = patterns.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var pattern in patternList)
        {
            var regexPattern = "^" + Regex.Escape(pattern)
                .Replace("\\*", ".*")
                .Replace("\\?", ".") + "$";

            if (Regex.IsMatch(fileName, regexPattern, RegexOptions.IgnoreCase))
                return true;
        }

        return false;
    }
}
