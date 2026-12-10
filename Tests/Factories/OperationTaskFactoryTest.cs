using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Operations;
using Core.Operations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Tests.DataBase;

namespace Tests.Factories
{
    public class OperationTaskFactoryTest : IDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly ServiceProvider _provider;
        private readonly RecordingLogger _logger = new();

        public OperationTaskFactoryTest()
        {
            _connection.Open();
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            // Не трогаем реальные БД и логи пользователя.
            services.AddSingleton<ISqliteDbContext>(new InMemorySqliteContext(_connection));
            services.AddSingleton<ILogger>(_logger);
            _provider = services.BuildServiceProvider();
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
                Assert.NotNull(scope.ServiceProvider.GetKeyedService<IExecuteOperation>(info.Id));
        }

        public void Dispose()
        {
            _provider.Dispose();
            _connection.Dispose();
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
