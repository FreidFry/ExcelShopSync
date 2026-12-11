using System.Windows.Input;
using Business.Services.Storage;
using Tests.Settings;
using global::Ui.AppConfigs;
using global::Ui.ModelView.View;
using ReactiveUI;

namespace Tests.Commands
{
    public class ReactiveCommandsTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();

        private MainViewModel CreateMain()
        {
            var files = new FileManager(null!, null!, null!, null!, null!, null!);
            var store = new SessionStateStore(_paths, new NullLogger());
            return TestTasks.CreateMain(store, files);
        }

        [Fact]
        public void CommandProperty_ReturnsSameInstance()
        {
            var vm = CreateMain();

            Assert.Same(vm.ExecuteTasksCommand, vm.ExecuteTasksCommand);
        }

        [Fact]
        public async Task FailedCommand_ReportsErrorInsteadOfThrowing_AndCanRunAgain()
        {
            var vm = CreateMain(); // навигация — null: команда упадёт
            Exception? caught = null;
            using var _ = vm.ShowSettingsCommand.ThrownExceptions.Subscribe(new CommandExceptionObserver(ex => caught = ex));
            ICommand command = vm.ShowSettingsCommand;

            command.Execute(null);
            // Ошибка приходит через планировщик, а не сразу.
            await WaitAsync(() => caught != null && command.CanExecute(null));

            Assert.IsType<NullReferenceException>(caught);
            Assert.True(command.CanExecute(null));
        }

        // Повторное нажатие во время работы не должно запускать команду ещё раз: кнопка недоступна.
        [Fact]
        public async Task AsyncCommand_IsDisabledWhileRunning()
        {
            var gate = new TaskCompletionSource();
            ICommand command = ReactiveCommand.CreateFromTask(() => gate.Task);
            var changed = 0;
            command.CanExecuteChanged += (_, _) => changed++;

            command.Execute(null);
            await WaitAsync(() => !command.CanExecute(null));
            Assert.False(command.CanExecute(null));

            gate.SetResult();
            await WaitAsync(() => command.CanExecute(null) && changed >= 2);

            Assert.True(command.CanExecute(null));
            Assert.True(changed >= 2);
        }

        private static async Task WaitAsync(Func<bool> condition)
        {
            for (var i = 0; i < 200 && !condition(); i++)
                await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        public void Dispose() => _paths.Dispose();
    }
}
