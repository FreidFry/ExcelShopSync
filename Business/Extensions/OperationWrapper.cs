using Core.Exceptions;

namespace Business.Extensions
{
    public static class OperationWrapper
    {
        /// <param name="context">Где случилась ошибка: имя файла или задачи.</param>
        /// <param name="operation">Имя задачи.</param>
        /// <returns><c>false</c> — была ошибка, она добавлена в <paramref name="errors"/>.</returns>
        public static bool Try(Action action, List<string> errors, string context, string operation)
        {
            try
            {
                action();
                return true;
            }
            catch (OperationCanceledException)
            {
                // Остановка пользователем — не ошибка листа: прерываем весь запуск.
                throw;
            }
            catch (ShopDataException ex)
            {
                errors.Add($"[{context}] {ex.Message} method: \"{operation}\"");
                return false;
            }
            catch (Exception ex)
            {
                errors.Add($"[{context}] {ex.Message}");
                return false;
            }
        }
    }
}
