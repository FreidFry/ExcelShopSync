using System.Reflection;
using System.Resources;

namespace Localization;

/// <summary>
/// Реестр сборок с <c>.resx</c>: строки лежат в разных проектах (Localization, Ui, модули),
/// а запрашиваются по короткому имени файла. Сборки регистрируются через <c>[ModuleInitializer]</c>.
/// </summary>
public static class LocalizationResourceCatalog
{
    private static readonly List<(Assembly Assembly, string ResourceRoot)> Entries = [];
    private static readonly Lock Sync = new();

    static LocalizationResourceCatalog()
    {
        Register(typeof(LocalizationResourceCatalog).Assembly, "Localization.Resources");
    }

    public static void Register(Assembly assembly, string resourceRoot)
    {
        lock (Sync)
        {
            if (Entries.Any(e => e.Assembly == assembly && e.ResourceRoot == resourceRoot))
                return;

            Entries.Add((assembly, resourceRoot));
        }
    }

    internal static ResourceManager GetManager(string baseName)
    {
        lock (Sync)
        {
            foreach (var (assembly, root) in Entries)
            {
                var fullBase = $"{root}.{baseName}";
                if (
                    assembly
                        .GetManifestResourceNames()
                        .Any(n => n.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase))
                )
                {
                    return new SingleFileResourceManager(fullBase, assembly);
                }
            }
        }

        throw new InvalidOperationException(
            $"Embedded resource '{baseName}' was not found. Register the owning assembly via {nameof(Register)}."
        );
    }
}
