using Avalonia.Styling;
using Core.Enums;
using Ui.AppConfigs;

namespace Tests.Settings
{
    public class ConfigManagerTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly NullLogger _logger = new();

        // Язык системы бывает «ru-UA» или «uk»: раньше такая программа была на английском.
        [Theory]
        [InlineData("ru-UA", "ru-RU")]
        [InlineData("uk", "uk-UA")]
        [InlineData("de-DE", "en-US")]
        public void SystemLanguage_IsMappedToSupportedOne(string system, string expected) =>
            Assert.Equal(
                expected,
                Localization.LocalizationManager.ToSupported(new System.Globalization.CultureInfo(system)).Name
            );

        // С сегодняшней датой автопроверка обновлений откладывалась, пока настройки не сохранят.
        [Fact]
        public void NoSettingsFile_UpdateWasNeverChecked() =>
            Assert.True(new ConfigManager(_paths, new NullLogger()).Current.LastUpdateCheck < DateTime.Now.Date);

        [Fact]
        public void Current_NoSettingsFile_UsesDefaults()
        {
            var manager = new ConfigManager(_paths, _logger);

            Assert.Equal(_paths.AppStorageRootPath, manager.Current.DataBasePath);
            Assert.True(manager.Current.CreateNewFileWhileSave);
            Assert.Equal(LanguaguesEnum.SupportedLanguagues.Automatic, manager.Current.Language);
        }

        [Fact]
        public void SaveSettings_UpdatesSharedInstanceAndRaisesEvents()
        {
            var manager = new ConfigManager(_paths, _logger);
            var shared = manager.Current;
            var changed = 0;
            var applied = 0;
            shared.SettingsChanged += () => changed++;
            manager.OnSettingsApplied += _ => applied++;

            var draft = manager.Load();
            draft.CreateNewFileWhileSave = false;
            draft.DataBasePath = Path.Combine(_paths.AppStorageRootPath, "db");
            manager.SaveSettings(draft);

            Assert.Same(shared, manager.Current);
            Assert.False(shared.CreateNewFileWhileSave);
            Assert.Equal(Path.Combine(_paths.AppStorageRootPath, "db"), shared.DataBasePath);
            Assert.Equal(1, changed);
            Assert.Equal(1, applied);
        }

        [Fact]
        public void Load_ReturnsCopy_EditsDoNotLeakUntilSaved()
        {
            var manager = new ConfigManager(_paths, _logger);

            var draft = manager.Load();
            draft.CreateNewFileWhileSave = false;

            Assert.NotSame(manager.Current, draft);
            Assert.True(manager.Current.CreateNewFileWhileSave);
        }

        [Fact]
        public void SaveSettings_RoundTripsThroughFile()
        {
            var first = new ConfigManager(_paths, _logger);
            var draft = first.Load();
            draft.CreateNewFileWhileSave = false;
            draft.AutoCheckUpdate = false;
            draft.Language = LanguaguesEnum.SupportedLanguagues.Russian;
            draft.ThemeVariant = ThemeVariant.Dark;
            draft.DataBasePath = Path.Combine(_paths.AppStorageRootPath, "db");
            first.SaveSettings(draft);

            var second = new ConfigManager(_paths, _logger);

            Assert.False(second.Current.CreateNewFileWhileSave);
            Assert.False(second.Current.AutoCheckUpdate);
            Assert.Equal(LanguaguesEnum.SupportedLanguagues.Russian, second.Current.Language);
            Assert.Same(ThemeVariant.Dark, second.Current.ThemeVariant);
            Assert.Equal(Path.Combine(_paths.AppStorageRootPath, "db"), second.Current.DataBasePath);
            Assert.Empty(_logger.Errors);
        }

        [Fact]
        public void SaveSettings_EmptyDataBasePath_FallsBackToDefault()
        {
            var manager = new ConfigManager(_paths, _logger);
            var draft = manager.Load();
            draft.DataBasePath = "  ";

            manager.SaveSettings(draft);

            Assert.Equal(_paths.AppStorageRootPath, manager.Current.DataBasePath);
        }

        [Fact]
        public void Constructor_CorruptSettingsFile_UsesDefaultsAndLogs()
        {
            File.WriteAllText(_paths.SettingsFilePath, "{ not json");

            var manager = new ConfigManager(_paths, _logger);

            Assert.True(manager.Current.CreateNewFileWhileSave);
            Assert.Single(_logger.Errors);
            Assert.Equal("{ not json", File.ReadAllText(_paths.SettingsFilePath + ".bad"));
        }

        // Настройки действуют, но о том, что они не записались, надо сказать пользователю.
        [Fact]
        public void SaveSettings_FileNotWritable_AppliesAndReturnsFalse()
        {
            Directory.CreateDirectory(_paths.SettingsFilePath);
            var manager = new ConfigManager(_paths, _logger);
            var draft = manager.Load();
            draft.CreateNewFileWhileSave = false;

            Assert.False(manager.SaveSettings(draft));
            Assert.False(manager.Current.CreateNewFileWhileSave);
        }

        public void Dispose() => _paths.Dispose();
    }
}
