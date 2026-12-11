using System.Globalization;
using Core.Interfaces;

namespace Localization;

public class LocalizationManager : ILocalizationManager
{
    // Язык системы: запоминаем, пока его не сменил язык программы.
    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentUICulture;

    // С явным статическим конструктором поле заполняется при создании первого экземпляра, а не позже.
    static LocalizationManager() { }

    public void SetCulture(string code)
    {
        var culture = ToSupported(FindCulture(code));
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        Loc.Instance.Culture = culture;
    }

    // Пустой код — «как в системе». Повреждённый код в settings.json не должен ронять запуск.
    private static CultureInfo FindCulture(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return SystemCulture;
        try
        {
            return CultureInfo.GetCultureInfo(code);
        }
        catch (CultureNotFoundException)
        {
            return SystemCulture;
        }
    }

    // Переводы и справка есть для трёх культур, а язык системы может быть «ru-UA» или просто «uk».
    public static CultureInfo ToSupported(CultureInfo culture) =>
        CultureInfo.GetCultureInfo(
            culture.TwoLetterISOLanguageName switch
            {
                "ru" => "ru-RU",
                "uk" => "uk-UA",
                _ => "en-US",
            }
        );
}
