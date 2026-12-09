using Ui.AppConfigs;

namespace Tests.Settings
{
    public class SessionStateStoreTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly NullLogger _logger = new();

        [Fact]
        public void Load_NoFile_ReturnsEmptyState()
        {
            var state = new SessionStateStore(_paths, _logger).Load();

            Assert.Empty(state.Tasks);
            Assert.Null(state.IncreasePercent);
            Assert.Empty(state.TargetPaths);
        }

        [Fact]
        public void SaveThenLoad_RoundTrips()
        {
            var store = new SessionStateStore(_paths, _logger);
            store.Save(
                new SessionState
                {
                    Tasks = ["ShouldSyncPrices", "ShouldRoundPrices"],
                    IncreasePercent = "15",
                    TargetPaths = [@"C:\shop.xlsx"],
                    SourcePaths = [@"C:\price.xlsx"],
                }
            );

            var state = new SessionStateStore(_paths, _logger).Load();

            Assert.Equal(["ShouldSyncPrices", "ShouldRoundPrices"], state.Tasks);
            Assert.Equal("15", state.IncreasePercent);
            Assert.Equal([@"C:\shop.xlsx"], state.TargetPaths);
            Assert.Equal([@"C:\price.xlsx"], state.SourcePaths);
        }

        [Fact]
        public void Load_CorruptFile_ReturnsEmptyStateAndLogs()
        {
            File.WriteAllText(Path.Combine(_paths.AppStorageRootPath, "session.json"), "{ not json");

            var state = new SessionStateStore(_paths, _logger).Load();

            Assert.Empty(state.Tasks);
            Assert.Single(_logger.Errors);
        }

        public void Dispose() => _paths.Dispose();
    }
}
