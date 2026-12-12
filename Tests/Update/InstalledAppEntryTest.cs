using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Setup;

namespace Tests.Update
{
    [SupportedOSPlatform("windows")]
    public class InstalledAppEntryTest
    {
        // Любой файл с версией: это сама сборка обновлятора.
        private static readonly string Executable = typeof(InstalledAppEntry).Assembly.Location;

        private static string? VersionAfterUpdate(string installLocation, string updatedDir)
        {
            Assert.SkipUnless(OperatingSystem.IsWindows(), "Registry exists only on Windows");

            var path = @"Software\ExcelShopSyncTests-" + Guid.NewGuid().ToString("N");
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(path);
                key.SetValue("InstallLocation", installLocation);
                key.SetValue("DisplayVersion", "old");

                InstalledAppEntry.UpdateVersion(updatedDir, Executable, path);

                return key.GetValue("DisplayVersion") as string;
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
            }
        }

        [Fact]
        public void UpdateVersion_InstalledProgram_WritesNewVersion()
        {
            // Inno Setup пишет папку с разделителем на конце, обновлятор получает её без него.
            var version = VersionAfterUpdate(@"C:\Apps\Ess\", @"c:\apps\ess");

            var expected = FileVersionInfo.GetVersionInfo(Executable).ProductVersion!.Split('+')[0];
            Assert.Equal(expected, version);
        }

        [Fact]
        public void UpdateVersion_PortableCopy_LeavesInstalledProgramEntry()
        {
            Assert.Equal("old", VersionAfterUpdate(@"C:\Apps\Ess\", @"D:\Portable\Ess"));
        }
    }
}
