using System.Windows.Input;

namespace Ui.ModelView
{
    public class AsyncRelayCommands : ICommand
    {
        private readonly Func<object?, Task> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public event EventHandler? CanExecuteChanged;

        public AsyncRelayCommands(
            Func<object?, Task> execute,
            Func<object?, bool>? canExecute = null
        )
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

        // async void неизбежен: ICommand.Execute синхронный. Исключения должен ловить сам делегат.
        public async void Execute(object? parameter) => await _execute(parameter);
    }
}
