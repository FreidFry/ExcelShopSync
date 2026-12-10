using Business.Services.Storage;
using Core.Properties;
using Ui.AppConfigs;
using Ui.ModelView.View;

namespace Tests.Settings
{
    public class SessionRestoreTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();

        private (MainViewModel vm, ProductProcessingOptions options, FileManager files) Create()
        {
            var options = new ProductProcessingOptions();
            var files = new FileManager(null!, null!, null!, null!, null!);
            var store = new SessionStateStore(_paths, new NullLogger());
            var vm = new MainViewModel(files, null!, null!, null!, null!, null!, null!, null!, null!, options, store, null!, null!);
            return (vm, options, files);
        }

        [Fact]
        public void SaveThenRestore_RestoresTasksPercentAndExistingFiles()
        {
            var existing = Path.Combine(_paths.AppStorageRootPath, "shop.xlsx");
            File.WriteAllText(existing, "x");
            var missing = Path.Combine(_paths.AppStorageRootPath, "gone.xlsx");

            var (first, _, firstFiles) = Create();
            first.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldSyncPrices));
            first.CheckBoxChange(true, nameof(ProductProcessingOptions.ShouldRoundPrices));
            first.IncreasePercentTextBox = "15";
            firstFiles.TargetPaths.AddRange([existing, missing]);
            first.SaveSession();

            var (second, options, secondFiles) = Create();
            var selected = second.RestoreSession();

            Assert.Contains(nameof(ProductProcessingOptions.ShouldSyncPrices), selected);
            Assert.Contains(nameof(ProductProcessingOptions.ShouldRoundPrices), selected);
            Assert.Equal([nameof(ProductProcessingOptions.ShouldSyncPrices)], second.TasksToRun);
            Assert.True(options.ShouldSyncPrices);
            Assert.True(options.ShouldRoundPrices);
            Assert.Equal("15", second.IncreasePercentTextBox);
            Assert.Equal([existing], secondFiles.TargetPaths);
        }

        [Fact]
        public void Restore_UnknownTaskName_IsIgnored()
        {
            new SessionStateStore(_paths, new NullLogger()).Save(new SessionState { Tasks = ["NoSuchTask"] });

            var (vm, _, _) = Create();
            var selected = vm.RestoreSession();

            Assert.Empty(selected);
            Assert.Empty(vm.TasksToRun);
        }

        public void Dispose() => _paths.Dispose();
    }
}
