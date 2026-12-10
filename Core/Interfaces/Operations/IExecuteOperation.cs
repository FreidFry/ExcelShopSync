namespace Core.Interfaces.Operations
{
    /// <summary>
    /// Операция синхронизации, выбираемая галочкой в окне. Регистрируется вместе с <see cref="Core.Operations.OperationInfo"/>.
    /// Ошибки не бросаются наружу, а собираются в <see cref="Errors"/> локализованными строками.
    /// </summary>
    public interface IExecuteOperation
    {
        Task Execute();

        List<string> Errors { get; }
    }
}
