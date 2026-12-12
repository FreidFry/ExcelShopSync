namespace Ui.AppConfigs;

/// <summary>Принимает исключения команд ReactiveUI, на которые никто не подписан.</summary>
public sealed class CommandExceptionObserver(Action<Exception> handle) : IObserver<Exception>
{
    public void OnNext(Exception value) => handle(value);

    public void OnError(Exception error) => handle(error);

    public void OnCompleted() { }
}
