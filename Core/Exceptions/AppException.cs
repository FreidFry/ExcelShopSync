namespace Core.Exceptions
{
    /// <summary>Ожидаемая ошибка приложения, текст которой можно показать пользователю.</summary>
    public class AppException(string message, Exception? inner = null) : Exception(message, inner);
}
