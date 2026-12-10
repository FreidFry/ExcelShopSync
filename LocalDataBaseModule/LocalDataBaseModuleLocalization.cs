using System.Runtime.CompilerServices;

namespace LocalDataBaseModule;

internal static class LocalDataBaseModuleLocalization
{
    // Регистрируем .resx модуля при загрузке сборки — до того, как окно запросит строки.
    [ModuleInitializer]
    internal static void RegisterLocalizationResources()
    {
        Localization.LocalizationResourceCatalog.Register(
            typeof(LocalDataBaseModuleLocalization).Assembly,
            "LocalDataBaseModule.Resources"
        );
    }
}
