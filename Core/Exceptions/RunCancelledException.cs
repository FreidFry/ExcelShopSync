namespace Core.Exceptions
{
    /// <summary>
    /// Пользователь отменил запуск, отвечая на вопрос: ничего не сохраняется. Наследник
    /// <see cref="OperationCanceledException"/>, потому что его все пробрасывают, а не считают ошибкой задачи.
    /// </summary>
    public class RunCancelledException() : OperationCanceledException("Run cancelled by user in a question.");
}
