using System.Runtime.CompilerServices;

namespace LocalDataBaseModule;

internal static class LocalDataBaseModuleLocalization
{
    [ModuleInitializer]
    internal static void RegisterLocalizationResources()
    {
        Localization.LocalizationResourceCatalog.Register(
            typeof(LocalDataBaseModuleLocalization).Assembly,
            "LocalDataBaseModule.Resources"
        );
    }
}
