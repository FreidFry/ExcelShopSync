using Business.Services.Storage;
using Core.Operations;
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
            return (TestTasks.CreateMain(store, files, options), options, files);
        }

        private static string Percent(MainViewModel vm) =>
            vm.Tasks.Find(OperationIds.IncreasePrices)!.Details!.Editor!.Value;

        [Fact]
        public void SaveThenRestore_RestoresTasksPercentAndExistingFiles()
        {
            var existing = Path.Combine(_paths.AppStorageRootPath, "shop.xlsx");
            File.WriteAllText(existing, "x");
            var missing = Path.Combine(_paths.AppStorageRootPath, "gone.xlsx");

            var (first, _, firstFiles) = Create();
            first.Tasks.Check(OperationIds.SyncPrices);
            first.Tasks.Check(OperationIds.RoundPrices);
            first.Tasks.Find(OperationIds.IncreasePrices)!.Details!.Editor!.Value = "15";
            firstFiles.TargetPaths.AddRange([existing, missing]);
            first.SaveSession();

            var (second, options, secondFiles) = Create();
            second.RestoreSession();

            Assert.Equal([OperationIds.SyncPrices], second.Tasks.Selected);
            Assert.True(second.Tasks.Find(OperationIds.RoundPrices)!.IsChecked);
            Assert.True(options.IsSelected(OperationIds.SyncPrices));
            Assert.True(options.IsSelected(OperationIds.RoundPrices));
            Assert.Equal("15", Percent(second));
            Assert.Equal([existing], secondFiles.TargetPaths);
        }

        // Файл, записанный прошлой версией: процент лежит отдельным полем.
        [Fact]
        public void Restore_OldFormat_KeepsPercent()
        {
            File.WriteAllText(
                Path.Combine(_paths.AppStorageRootPath, "session.json"),
                """{ "Tasks": ["ShouldIncreasePrices"], "IncreasePercent": "25" }"""
            );

            var (vm, _, _) = Create();
            vm.RestoreSession();

            Assert.Equal([OperationIds.IncreasePrices], vm.Tasks.Selected);
            Assert.Equal("25", Percent(vm));
        }

        [Fact]
        public void Restore_UnknownTaskName_IsIgnored()
        {
            new SessionStateStore(_paths, new NullLogger()).Save(new SessionState { Tasks = ["NoSuchTask"] });

            var (vm, _, _) = Create();
            vm.RestoreSession();

            Assert.Empty(vm.Tasks.Selected);
        }

        public void Dispose() => _paths.Dispose();
    }
}
