using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Audit;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.UI.ViewModels;

public partial class AuditLogViewModel : ObservableObject
{
    private readonly IAuditLogger _audit;
    private readonly ILogger<AuditLogViewModel> _logger;

    private List<AuditLog> _allEntries = new();

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private ObservableCollection<AuditLog> _entries = new();
    [ObservableProperty] private string _statusMessage = string.Empty;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private AuditOperationType? _selectedOperationType;
    [ObservableProperty] private DateTime? _filterSinceDate;

    public IReadOnlyList<AuditOperationType?> OperationTypes { get; } = BuildOperationTypes();

    public AuditLogViewModel(IAuditLogger audit, ILogger<AuditLogViewModel> logger)
    {
        _audit = audit;
        _logger = logger;
    }

    private static IReadOnlyList<AuditOperationType?> BuildOperationTypes()
    {
        var list = new List<AuditOperationType?> { null };
        list.AddRange(Enum.GetValues<AuditOperationType>().Cast<AuditOperationType?>());
        return list;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            _allEntries = await _audit.GetRecentAsync(take: 500);
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load audit log");
            StatusMessage = $"Failed: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void ClearFilter()
    {
        SearchText = string.Empty;
        SelectedOperationType = null;
        FilterSinceDate = null;
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnSelectedOperationTypeChanged(AuditOperationType? value) => ApplyFilter();
    partial void OnFilterSinceDateChanged(DateTime? value) => ApplyFilter();

    private void ApplyFilter()
    {
        IEnumerable<AuditLog> q = _allEntries;

        if (SelectedOperationType is { } op)
            q = q.Where(e => e.OperationType == op);

        if (FilterSinceDate is { } since)
        {
            var sinceUtc = since.ToUniversalTime();
            q = q.Where(e => e.Timestamp >= sinceUtc);
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var needle = SearchText.Trim();
            q = q.Where(e =>
                (e.Description?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.EntityName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.EntityType?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Username?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.ErrorMessage?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var filtered = q.ToList();
        Entries = new ObservableCollection<AuditLog>(filtered);

        var total = _allEntries.Count;
        StatusMessage = filtered.Count == total
            ? $"Showing {total} most recent entries"
            : $"Showing {filtered.Count} of {total} entries";
    }
}
