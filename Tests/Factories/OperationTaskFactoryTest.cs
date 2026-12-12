using Business.Pipeline;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Operations;
using Core.Operations;
using Microsoft.Extensions.DependencyInjection;
using Tests.Settings;

namespace Tests.Factories
{
    public class OperationTaskFactoryTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly ServiceProvider _provider;
        private readonly RecordingLogger _logger = new();

        public OperationTaskFactoryTest()
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            // Не трогаем реальные БД и логи пользователя.
            services.AddSingleton<IAppPathsProvider>(_paths);
            services.AddSingleton<ILogger>(_logger);
            _provider = services.BuildServiceProvider();
            _provider.GetRequiredService<IDataBaseInitializer>().InitializeDatabase();
        }

        [Fact]
        public async Task ExecuteOperations_RunsTwice_ResolvesOperationsPerRun()
        {
            var factory = _provider.GetRequiredService<IOperationTaskFactory>();

            await factory.ExecuteOperations(["ShouldSyncPrices"]);
            await factory.ExecuteOperations(["ShouldSyncPrices"]);

            Assert.Equal(2, _logger.Messages.Count(m => m.Contains("Start SyncPrice")));
            Assert.Equal(2, _logger.Messages.Count(m => m.Contains("Finish without errors")));
        }

        // Описание без зарегистрированной операции уронило бы запуск у пользователя.
        [Fact]
        public void EveryOperationInfo_HasOperation()
        {
            using var scope = _provider.CreateScope();

            foreach (var info in scope.ServiceProvider.GetRequiredService<OperationCatalog>().Operations)
                Assert.NotNull(scope.ServiceProvider.GetKeyedService<ISyncOperation>(info.Id));
        }

        public void Dispose()
        {
            _provider.Dispose();
            _paths.Dispose();
        }

        private sealed class RecordingLogger : ILogger
        {
            public List<string> Messages { get; } = [];

            public void Log(string message, string? pref = null) => Messages.Add(message);

            public void LogError(string message, string member = "", string file = "") =>
                Messages.Add("ERROR: " + message);

            public void LogInfo(string message) => Messages.Add(message);

            public void LogWarning(string message, string member = "", string file = "") =>
                Messages.Add("WARNING: " + message);
        }
    }
}
