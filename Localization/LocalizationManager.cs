using System.Globalization;
using Core.Interfaces;

namespace Localization;

public class LocalizationManager : ILocalizationManager
{
    public void SetCulture(string code)
    {
        CultureInfo culture = string.IsNullOrEmpty(code)
            // Пустой код — «как в системе».
            ? new(CultureInfo.InstalledUICulture.Name)
            : new(code);
        ApplyCulture(culture);
    }

    public void SetCulture(CultureInfo culture) => ApplyCulture(culture);

    private static void ApplyCulture(CultureInfo culture)
    {
        Thread.CurrentThread.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;

        Loc.Instance.Refresh();
    }
}
