using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace IntunePackager.UI.Converters;

public class StepToColorConverter : IValueConverter
{
    private static readonly System.Windows.Media.Brush ActiveBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 245, 255)); // Cyan
    private static readonly System.Windows.Media.Brush CompletedBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 255, 159)); // Green
    private static readonly System.Windows.Media.Brush InactiveBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 42, 74)); // Dark

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int currentStep && parameter is string stepStr && int.TryParse(stepStr, out int step))
        {
            if (currentStep > step) return CompletedBrush;
            if (currentStep == step) return ActiveBrush;
            return InactiveBrush;
        }
        return InactiveBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StepToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int currentStep && parameter is string stepStr && int.TryParse(stepStr, out int step))
        {
            return currentStep == step ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StepToButtonTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int step)
        {
            return step switch
            {
                5 => "Create Package →",
                _ => "Next →"
            };
        }
        return "Next →";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
