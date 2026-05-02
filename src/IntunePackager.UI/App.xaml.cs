using System.IO;
using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using IntunePackager.Core.Analysis;
using IntunePackager.Core.Audit;
using IntunePackager.Core.Database;
using IntunePackager.Core.Detection;
using IntunePackager.Core.Packaging;
using IntunePackager.Core.Security;
using IntunePackager.Core.Settings;
using IntunePackager.Core.Templates;
using IntunePackager.Core.Tools;
using IntunePackager.UI.Services;
using IntunePackager.UI.ViewModels;

namespace IntunePackager.UI;

public partial class App : System.Windows.Application
{
    private readonly IHost _host;

    public App()
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IntunePackager", "logs", "app-.log");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
            .WriteTo.File(logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .Enrich.FromLogContext()
            .CreateLogger();

        _host = Host.CreateDefaultBuilder()
            .UseSerilog()
            .ConfigureServices((_, services) => ConfigureServices(services))
            .Build();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddDbContextFactory<PackageDbContext>(options =>
        {
            options.UseSqlite($"Data Source={PackageDbContext.DefaultDatabasePath}");
        });

        services.AddSingleton<HttpClient>(_ => new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5),
            DefaultRequestHeaders = { { "User-Agent", "IntunePackager/1.0" } },
        });

        services.AddSingleton<FileHasher>();
        services.AddSingleton<SignatureValidator>();
        services.AddSingleton<PathValidator>();
        services.AddSingleton<InstallerDetector>();
        services.AddSingleton<MsiAnalyzer>();
        services.AddSingleton<ExeAnalyzer>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IAuditLogger, AuditLogger>();
        services.AddSingleton<InstallerAnalyzerService>();
        services.AddSingleton<IntunePackageService>();
        services.AddSingleton<PackageValidator>();
        services.AddSingleton<DetectionRuleGenerator>();
        services.AddSingleton<TemplateService>();
        services.AddSingleton<PackageRepository>();
        services.AddSingleton<ToolDownloader>();

        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ThemeService>();

        services.AddTransient<MainViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<PackageWizardViewModel>();
        services.AddTransient<BatchProcessViewModel>();
        services.AddTransient<AnalysisViewModel>();
        services.AddTransient<DetectionRuleViewModel>();
        services.AddTransient<TemplatesViewModel>();
        services.AddTransient<TemplateEditorViewModel>();
        services.AddTransient<HistoryViewModel>();
        services.AddTransient<PackageDetailViewModel>();
        services.AddTransient<AuditLogViewModel>();
        services.AddTransient<SettingsViewModel>();
    }

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        try
        {
            await _host.StartAsync();

            var contextFactory = _host.Services.GetRequiredService<IDbContextFactory<PackageDbContext>>();
            try
            {
                await using var context = await contextFactory.CreateDbContextAsync();
                await context.InitializeAsync();
            }
            catch (Exception dbEx)
            {
                Log.Error(dbEx, "Database initialization failed");
                System.Windows.MessageBox.Show(
                    $"Database initialization failed:\n\n{dbEx.Message}\n\n" +
                    "If this persists, you can manually delete the file:\n" +
                    PackageDbContext.DefaultDatabasePath,
                    "Database Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                Shutdown(1);
                return;
            }

            // Apply the persisted theme (if any) before showing the main window so
            // the first render uses the user's choice.
            var settings = _host.Services.GetRequiredService<ISettingsService>();
            var themeService = _host.Services.GetRequiredService<ThemeService>();
            var savedTheme = await settings.GetStringAsync(SettingKeys.Theme, ThemeService.AvailableThemes[0].Name);
            if (!string.IsNullOrEmpty(savedTheme) &&
                !string.Equals(savedTheme, themeService.CurrentThemeName, StringComparison.OrdinalIgnoreCase))
            {
                themeService.ApplyTheme(savedTheme);
            }
            else
            {
                themeService.ApplyTheme(ThemeService.AvailableThemes[0].Name);
            }

            themeService.ThemeChanged += OnThemeChanged;

            ShowMainWindow();

            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Application startup failed");
            System.Windows.MessageBox.Show(
                $"Startup error: {ex.Message}\n\n{ex.InnerException?.Message}",
                "IntunePackager Error",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void ShowMainWindow(string? initialView = null)
    {
        var window = new MainWindow();
        var vm = _host.Services.GetRequiredService<MainViewModel>();
        window.DataContext = vm;
        if (!string.IsNullOrEmpty(initialView) && initialView != "Dashboard")
            vm.NavigateCommand.Execute(initialView);

        MainWindow = window;
        window.Show();
    }

    private void OnThemeChanged(object? sender, string newTheme)
    {
        Dispatcher.Invoke(() =>
        {
            try
            {
                var oldWindow = MainWindow;
                var oldVm = oldWindow?.DataContext as MainViewModel;
                var resumeView = oldVm?.CurrentView ?? "Dashboard";

                ShowMainWindow(resumeView);
                oldWindow?.Close();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to refresh main window after theme change");
            }
        });
    }

    protected override async void OnExit(System.Windows.ExitEventArgs e)
    {
        try
        {
            await _host.StopAsync();
            _host.Dispose();
        }
        finally
        {
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }

    public static T GetService<T>() where T : class
    {
        var app = (App)Current;
        return app._host.Services.GetRequiredService<T>();
    }
}
