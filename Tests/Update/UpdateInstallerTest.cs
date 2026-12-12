using System.Formats.Tar;
using System.IO.Compression;
using Setup;

namespace Tests.Update
{
    public class UpdateInstallerTest : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ess-update-" + Guid.NewGuid().ToString("N"));
        private string InstallDir => Path.Combine(_root, "app");

        public UpdateInstallerTest() => Directory.CreateDirectory(InstallDir);

        public void Dispose()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        private string MakeZip(params (string Path, string Content)[] files)
        {
            var path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".zip");
            using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
            return path;
        }

        private void WriteInstalled(string rel, string content)
        {
            var path = Path.Combine(InstallDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        private string ReadInstalled(string rel) => File.ReadAllText(Path.Combine(InstallDir, rel));

        private void AssertNoServiceDirectories()
        {
            Assert.False(Directory.Exists(Path.Combine(InstallDir, UpdateInstaller.StagingDirName)));
            Assert.False(Directory.Exists(Path.Combine(InstallDir, UpdateInstaller.BackupDirName)));
            Assert.False(Directory.Exists(Path.Combine(InstallDir, UpdateInstaller.TrashDirName)));
        }

        [Fact]
        public void Install_ReplacesFilesRemovesStaleAndKeepsUserFiles()
        {
            WriteInstalled("Ui.exe", "old");
            WriteInstalled(Path.Combine("Web", "Guid.html"), "old guide");
            WriteInstalled("Removed.dll", "old");
            WriteInstalled(Path.Combine("Gone", "x.txt"), "old");
            WriteInstalled(Path.Combine("UserData", "db.sqlite"), "user data");
            File.WriteAllLines(
                Path.Combine(InstallDir, UpdateInstaller.ManifestFileName),
                ["Ui.exe", Path.Combine("Web", "Guid.html"), "Removed.dll", Path.Combine("Gone", "x.txt")]
            );
            var archive = MakeZip(("Ui.exe", "new"), ("Web/Guid.html", "new guide"), ("New.dll", "added"));

            UpdateInstaller.Install(archive, InstallDir, isZip: true);

            Assert.Equal("new", ReadInstalled("Ui.exe"));
            Assert.Equal("new guide", ReadInstalled(Path.Combine("Web", "Guid.html")));
            Assert.Equal("added", ReadInstalled("New.dll"));
            Assert.False(File.Exists(Path.Combine(InstallDir, "Removed.dll")));
            Assert.False(Directory.Exists(Path.Combine(InstallDir, "Gone")));
            // Файлы, которых нет в манифесте, принадлежат пользователю и остаются.
            Assert.Equal("user data", ReadInstalled(Path.Combine("UserData", "db.sqlite")));
            Assert.Equal(
                ["New.dll", "Ui.exe", Path.Combine("Web", "Guid.html")],
                File.ReadAllLines(Path.Combine(InstallDir, UpdateInstaller.ManifestFileName)).Order()
            );
            AssertNoServiceDirectories();
        }

        [Fact]
        public void Install_WithoutManifest_DeletesNothingExtra()
        {
            WriteInstalled("Ui.exe", "old");
            WriteInstalled("Unknown.dll", "old");

            UpdateInstaller.Install(MakeZip(("Ui.exe", "new")), InstallDir, isZip: true);

            Assert.Equal("new", ReadInstalled("Ui.exe"));
            Assert.True(File.Exists(Path.Combine(InstallDir, "Unknown.dll")));
        }

        [Fact]
        public void Install_Failure_RollsBackToPreviousVersion()
        {
            WriteInstalled("Ui.exe", "old");
            // Файл с именем будущей папки: перенос "Conflict/a.txt" упадёт.
            WriteInstalled("Conflict", "old file");
            var archive = MakeZip(("Ui.exe", "new"), ("Conflict/a.txt", "new"));

            Assert.ThrowsAny<IOException>(() => UpdateInstaller.Install(archive, InstallDir, isZip: true));

            Assert.Equal("old", ReadInstalled("Ui.exe"));
            Assert.Equal("old file", ReadInstalled("Conflict"));
            Assert.False(File.Exists(Path.Combine(InstallDir, UpdateInstaller.ManifestFileName)));
            AssertNoServiceDirectories();
        }

        [Fact]
        public void Install_ArchiveEntryOutsideTarget_IsRejectedWithoutChanges()
        {
            WriteInstalled("Ui.exe", "old");
            var archive = MakeZip(("Ui.exe", "new"), ("../evil.txt", "x"));

            Assert.Throws<InvalidDataException>(() => UpdateInstaller.Install(archive, InstallDir, isZip: true));

            Assert.Equal("old", ReadInstalled("Ui.exe"));
            Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
            AssertNoServiceDirectories();
        }

        [Fact]
        public void RecoverInterruptedInstall_RestoresBackedUpFiles()
        {
            WriteInstalled("Ui.exe", "half-installed new");
            WriteInstalled(Path.Combine(UpdateInstaller.BackupDirName, "Ui.exe"), "old");
            WriteInstalled(Path.Combine(UpdateInstaller.BackupDirName, "Removed.dll"), "old");

            UpdateInstaller.RecoverInterruptedInstall(InstallDir);

            Assert.Equal("old", ReadInstalled("Ui.exe"));
            Assert.Equal("old", ReadInstalled("Removed.dll"));
            AssertNoServiceDirectories();
        }

        [Fact]
        public void Install_TarGz_WithDotPrefixedEntries()
        {
            WriteInstalled("Ui", "old");
            var archive = Path.Combine(_root, "update.tar.gz");
            using (var fs = File.Create(archive))
            using (var gzip = new GZipStream(fs, CompressionLevel.Fastest))
            using (var tar = new TarWriter(gzip))
            {
                // Так пишет `tar -czf ... .` в CI: корневая папка "./" и пути с "./".
                tar.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "./"));
                foreach (var (name, content) in new[] { ("./Ui", "new"), ("./Web/Guid.html", "guide") })
                {
                    var entry = new PaxTarEntry(TarEntryType.RegularFile, name)
                    {
                        DataStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content)),
                    };
                    tar.WriteEntry(entry);
                }
            }

            UpdateInstaller.Install(archive, InstallDir, isZip: false);

            Assert.Equal("new", ReadInstalled("Ui"));
            Assert.Equal("guide", ReadInstalled(Path.Combine("Web", "Guid.html")));
            AssertNoServiceDirectories();
        }
    }
}
