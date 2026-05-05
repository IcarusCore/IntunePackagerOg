using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.UI.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    private readonly ILogger<DashboardViewModel> _logger;
    private readonly IDbContextFactory<PackageDbContext> _contextFactory;

    [ObservableProperty] private int _totalPackages;
    [ObservableProperty] private int _totalVersions;
    [ObservableProperty] private int _templatesCount;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalPackageSizeFormatted))]
    private long _totalPackageSize;
    [ObservableProperty] private List<PackagedApp> _recentPackages = new();
    [ObservableProperty] private List<AppVersion> _recentVersions = new();
    [ObservableProperty] private bool _isLoading = true;
    [ObservableProperty] private string? _loadError;

    public DashboardViewModel(
        ILogger<DashboardViewModel> logger,
        IDbContextFactory<PackageDbContext> contextFactory)
    {
        _logger = logger;
        _contextFactory = contextFactory;
        _ = SafeLoadDashboardDataAsync();
    }

    private async Task SafeLoadDashboardDataAsync()
    {
        try
        {
            await LoadDashboardDataAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error loading dashboard");
            LoadError = $"Failed to load dashboard: {ex.Message}";
            IsLoading = false;
        }
    }

    private async Task LoadDashboardDataAsync()
    {
        try
        {
            IsLoading = true;
            LoadError = null;
            await using var context = await _contextFactory.CreateDbContextAsync();

            TotalPackages = await context.PackagedApps.CountAsync();
            TotalVersions = await context.AppVersions.CountAsync();
            TemplatesCount = await context.AppTemplates.Where(t => t.IsActive).CountAsync();
            TotalPackageSize = await context.AppVersions.SumAsync(v => v.IntunewinSize);

            RecentPackages = await context.PackagedApps
                .OrderByDescending(p => p.UpdatedAt)
                .Take(5)
                .ToListAsync();

            RecentVersions = await context.AppVersions
                .Include(v => v.PackagedApp)
                .OrderByDescending(v => v.CreatedAt)
                .Take(10)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading dashboard data");
            LoadError = $"Failed to load dashboard: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task RefreshAsync() => SafeLoadDashboardDataAsync();

    public string TotalPackageSizeFormatted => FormatSize(TotalPackageSize);

    private static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
