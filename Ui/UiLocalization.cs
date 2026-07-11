using System.Runtime.CompilerServices;

namespace Ui;

internal static class UiLocalization
{
    [ModuleInitializer]
    internal static void RegisterLocalizationResources()
    {
        Localization.LocalizationResourceCatalog.Register(
            typeof(UiLocalization).Assembly,
            "Ui.Resources"
        );
    }
}
