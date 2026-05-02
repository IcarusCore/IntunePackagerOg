namespace IntunePackager.UI.Services;

public interface IDialogService
{
    Task ShowErrorAsync(string title, string message);
    Task ShowInfoAsync(string title, string message);
    Task<bool> ShowConfirmAsync(string title, string message);
}

public class DialogService : IDialogService
{
    public Task ShowErrorAsync(string title, string message)
    {
        InvokeOnUi(() =>
            System.Windows.MessageBox.Show(message, title, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error));
        return Task.CompletedTask;
    }

    public Task ShowInfoAsync(string title, string message)
    {
        InvokeOnUi(() =>
            System.Windows.MessageBox.Show(message, title, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information));
        return Task.CompletedTask;
    }

    public Task<bool> ShowConfirmAsync(string title, string message)
    {
        var result = false;
        InvokeOnUi(() =>
        {
            result = System.Windows.MessageBox.Show(message, title,
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question) == System.Windows.MessageBoxResult.Yes;
        });
        return Task.FromResult(result);
    }

    private static void InvokeOnUi(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess()) action();
        else dispatcher.Invoke(action);
    }
}

public interface INavigationService
{
    void Navigate(string viewName);
}

public class NavigationService : INavigationService
{
    public void Navigate(string viewName)
    {
        // Navigation is handled by MainViewModel; this stub exists for future external triggers.
    }
}
