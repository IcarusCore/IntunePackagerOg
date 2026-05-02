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

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private ObservableCollection<AuditLog> _entries = new();
    [ObservableProperty] private string _statusMessage = string.Empty;

    public AuditLogViewModel(IAuditLogger audit, ILogger<AuditLogViewModel> logger)
    {
        _audit = audit;
        _logger = logger;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var entries = await _audit.GetRecentAsync(take: 500);
            Entries = new ObservableCollection<AuditLog>(entries);
            StatusMessage = $"Showing {entries.Count} most recent entries";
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
}
