using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Packaging;

namespace IntunePackager.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ILogger<MainViewModel> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IntunePackageService _packageService;

    [ObservableProperty] private object? _currentViewModel;
    [ObservableProperty] private string _currentView = "Dashboard";
    [ObservableProperty] private string _toolStatusText = "Checking...";
    [ObservableProperty] private System.Windows.Media.Brush _toolStatusColor = System.Windows.Media.Brushes.Gray;

    public MainViewModel(
        ILogger<MainViewModel> logger,
        IServiceProvider serviceProvider,
        IntunePackageService packageService)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _packageService = packageService;

        NavigateCommand.Execute("Dashboard");
        _ = SafeRefreshToolStatusAsync();
    }

    private async Task SafeRefreshToolStatusAsync()
    {
        try
        {
            await RefreshToolStatusAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error during tool status refresh");
            ToolStatusText = "Error checking tool";
            ToolStatusColor = System.Windows.Media.Brushes.Red;
        }
    }

    [RelayCommand]
    private void Navigate(string viewName)
    {
        _logger.LogDebug("Navigating to: {ViewName}", viewName);
        CurrentView = viewName;

        CurrentViewModel = viewName switch
        {
            "Dashboard" => _serviceProvider.GetRequiredService<DashboardViewModel>(),
            "PackageWizard" => _serviceProvider.GetRequiredService<PackageWizardViewModel>(),
            "BatchProcess" => _serviceProvider.GetRequiredService<BatchProcessViewModel>(),
            "Analysis" => _serviceProvider.GetRequiredService<AnalysisViewModel>(),
            "DetectionRule" => _serviceProvider.GetRequiredService<DetectionRuleViewModel>(),
            "Templates" => _serviceProvider.GetRequiredService<TemplatesViewModel>(),
            "History" => _serviceProvider.GetRequiredService<HistoryViewModel>(),
            "Audit" => _serviceProvider.GetRequiredService<AuditLogViewModel>(),
            "Settings" => _serviceProvider.GetRequiredService<SettingsViewModel>(),
            _ => _serviceProvider.GetRequiredService<DashboardViewModel>(),
        };
    }

    public async Task RefreshToolStatusAsync()
    {
        try
        {
            if (await _packageService.IsToolAvailableAsync())
            {
                var version = await _packageService.GetToolVersionAsync();
                ToolStatusText = $"IntuneWinAppUtil {version ?? "Ready"}";
                ToolStatusColor = System.Windows.Media.Brushes.LimeGreen;
            }
            else
            {
                ToolStatusText = "Tool not found - go to Settings";
                ToolStatusColor = System.Windows.Media.Brushes.OrangeRed;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking tool status");
            ToolStatusText = "Error checking tool";
            ToolStatusColor = System.Windows.Media.Brushes.Red;
        }
    }
}
