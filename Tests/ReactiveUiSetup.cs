using System.Runtime.CompilerServices;
using ReactiveUI.Builder;
using ReactiveUI.Primitives.Concurrency;

namespace Tests
{
    internal static class ReactiveUiSetup
    {
        // В приложении ReactiveUI настраивает Program (UseReactiveUI); без настройки команды в тестах не создать.
        [ModuleInitializer]
        internal static void Initialize() =>
            RxAppBuilder.CreateReactiveUIBuilder()
                // UI-потока в тестах нет: без этого состояние команд менялось бы в пуле потоков, и тесты были бы нестабильны.
                .WithMainThreadScheduler(Sequencer.Immediate)
                .WithCoreServices()
                .BuildApp();
    }
}
