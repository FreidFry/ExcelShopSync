namespace Core.Reports
{
    /// <summary>Сколько занял этап запуска.</summary>
    /// <param name="Name">Название на языке программы.</param>
    /// <param name="IsWaiting">Ожидание ответа пользователя: в общее время не входит.</param>
    public sealed record StageTime(string Name, TimeSpan Time, bool IsWaiting = false);
}
