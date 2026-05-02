using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Packaging;
using IntunePackager.UI.Services;

namespace IntunePackager.UI.ViewModels;

public partial class HistoryViewModel : ObservableObject
{
    private readonly PackageRepository _repository;
    private readonly IDialogService _dialogService;
    private readonly IServiceProvider _services;
    private readonly ILogger<HistoryViewModel> _logger;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPackages))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPackages))]
    private ObservableCollection<PackagedApp> _packages = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    [NotifyPropertyChangedFor(nameof(CanShowDetails))]
    private PackagedApp? _selectedPackage;

    [ObservableProperty] private string _searchText = string.Empty;

    public bool HasNoPackages => !IsLoading && Packages.Count == 0;
    public bool CanDelete => SelectedPackage != null;
    public bool CanShowDetails => SelectedPackage != null;

    public HistoryViewModel(
        PackageRepository repository,
        IDialogService dialogService,
        IServiceProvider services,
        ILogger<HistoryViewModel> logger)
    {
        _repository = repository;
        _dialogService = dialogService;
        _services = services;
        _logger = logger;
    }

    [RelayCommand]
    public async Task LoadHistoryAsync()
    {
        IsLoading = true;
        try
        {
            var packages = await _repository.SearchAsync(SearchText, take: 200);
            Packages = new ObservableCollection<PackagedApp>(packages);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load history");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public Task SearchAsync() => LoadHistoryAsync();

    [RelayCommand]
    private async Task DeleteSelectedAsync()
    {
        if (SelectedPackage == null) return;
        if (!await _dialogService.ShowConfirmAsync("Delete Package",
                $"Delete package '{SelectedPackage.Name}' and all its versions and detection rules?"))
            return;

        var toDelete = SelectedPackage;
        if (await _repository.DeleteAsync(toDelete.Id))
        {
            Packages.Remove(toDelete);
            SelectedPackage = null;
        }
    }

    [RelayCommand]
    private async Task ShowDetailsAsync()
    {
        if (SelectedPackage == null) return;

        var detailVm = _services.GetRequiredService<PackageDetailViewModel>();
        await detailVm.LoadAsync(SelectedPackage.Id);

        var window = new Views.PackageDetailWindow
        {
            DataContext = detailVm,
            Owner = System.Windows.Application.Current.MainWindow,
        };
        window.ShowDialog();
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (SelectedPackage == null) return;
        var path = SelectedPackage.SourceFilePath;
        if (string.IsNullOrEmpty(path)) return;
        var dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && System.IO.Directory.Exists(dir))
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true,
            });
        }
    }
}
