using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Ui.ModelView.Base
{
    public abstract class ViewModelBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        protected Dictionary<string, ICommand> CommandsList = [];

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(
            ref T field,
            T value,
            [CallerMemberName] string? propertyName = null
        )
        {
            if (Equals(field, value))
                return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        /// <summary>
        /// Возвращает команду, созданную при первом обращении. Свойства-команды с <c>=&gt; new(...)</c>
        /// создавали бы новый объект на каждое чтение привязкой.
        /// </summary>
        protected ICommand AddOrGetCommand(string commandName, ICommand command)
        {
            if (CommandsList.TryGetValue(commandName, out var result))
                return result;

            CommandsList[commandName] = command;
            return command;
        }
    }
}
