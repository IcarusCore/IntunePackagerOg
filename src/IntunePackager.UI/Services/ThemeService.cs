using Application = System.Windows.Application;
using ResourceDictionary = System.Windows.ResourceDictionary;

namespace IntunePackager.UI.Services;

public record ThemeInfo(string Name, string Description, string ResourcePath);

/// <summary>
/// Manages the active visual theme. Swaps the brush dictionary at runtime
/// and raises <see cref="ThemeChanged"/> so the host can refresh its windows.
/// </summary>
public class ThemeService
{
    public static IReadOnlyList<ThemeInfo> AvailableThemes { get; } = new List<ThemeInfo>
    {
        new("Cyberpunk Dark", "Neon cyan and magenta on near-black",          "Themes/Brushes.CyberpunkDark.xaml"),
        new("Nord Frost",     "Cool blues and slate grays — Nord palette",    "Themes/Brushes.NordFrost.xaml"),
        new("Light Modern",   "Clean light theme with Microsoft blue accent", "Themes/Brushes.LightModern.xaml"),
        new("Matrix Green",   "Terminal-inspired neon green on near-black",   "Themes/Brushes.MatrixGreen.xaml"),
        new("Indigo Night",   "Deep indigo with cool violet accents",         "Themes/Brushes.IndigoNight.xaml"),
    };

    public string CurrentThemeName { get; private set; } = AvailableThemes[0].Name;

    /// <summary>
    /// Raised after the theme dictionary has been swapped.
    /// Subscribers should refresh any pre-realized windows.
    /// </summary>
    public event EventHandler<string>? ThemeChanged;

    public ThemeInfo? Resolve(string name) =>
        AvailableThemes.FirstOrDefault(t =>
            string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    public void ApplyTheme(string themeName)
    {
        var info = Resolve(themeName);
        if (info == null) return;

        var newDict = new ResourceDictionary
        {
            Source = new Uri(info.ResourcePath, UriKind.Relative),
        };

        var app = Application.Current;
        if (app == null) return;

        var dictionaries = app.Resources.MergedDictionaries;

        // Replace any existing brushes dictionary; otherwise insert at the front.
        var existingIndex = -1;
        for (int i = 0; i < dictionaries.Count; i++)
        {
            if (dictionaries[i].Source is { } src &&
                src.OriginalString.Contains("Brushes.", StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex >= 0)
            dictionaries[existingIndex] = newDict;
        else
            dictionaries.Insert(0, newDict);

        CurrentThemeName = info.Name;
        ThemeChanged?.Invoke(this, info.Name);
    }
}
