using System.Runtime.CompilerServices;

namespace WPFAboutF4Labs;

internal static class WpfAboutLocalization
{
    [ModuleInitializer]
    internal static void RegisterLocalizationResources()
    {
        Localization.LocalizationResourceCatalog.Register(
            typeof(WpfAboutLocalization).Assembly,
            "WPFAboutF4Labs.Resources"
        );
    }
}
