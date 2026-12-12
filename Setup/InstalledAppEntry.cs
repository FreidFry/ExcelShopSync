using System.Diagnostics;
using Microsoft.Win32;

namespace Setup;

/// <summary>
/// Запись программы в списке установленных приложений Windows. Её создаёт установщик
/// (installer.iss), а автообновление идёт мимо него, и без правки там осталась бы старая версия.
/// </summary>
public static class InstalledAppEntry
{
    /// <summary>Раздел в HKCU: AppId из installer.iss с суффиксом «_is1», который добавляет Inno Setup.</summary>
    public const string RegistryPath =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7C0B5F0E-3D0B-4E0C-9E0B-5B1F3C6A2D84}_is1";

    /// <summary>Записывает версию установленного exe.</summary>
    public static void UpdateVersion(string installDir, string executable, string registryPath = RegistryPath)
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var key = Registry.CurrentUser.OpenSubKey(registryPath, writable: true);
        // Записи нет у распакованной из архива программы. А если она есть, но указывает на другую папку,
        // обновилась распакованная копия, а не установленная программа.
        if (key?.GetValue("InstallLocation") is not string location || !IsSameDirectory(location, installDir))
            return;

        // После «+» сборка дописывает номер коммита.
        var version = FileVersionInfo.GetVersionInfo(executable).ProductVersion?.Split('+')[0];
        if (!string.IsNullOrWhiteSpace(version))
            key.SetValue("DisplayVersion", version);
    }

    private static bool IsSameDirectory(string first, string second) =>
        first.Length > 0
        && string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
            StringComparison.OrdinalIgnoreCase
        );
}
