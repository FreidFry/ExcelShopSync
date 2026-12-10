namespace Core.Interfaces.DataBase;

/// <summary>
/// Отложенная запись правок из окна БД: изменения копятся и пишутся пачкой после паузы,
/// чтобы не писать в БД на каждое нажатие клавиши.
/// </summary>
public interface IDatabaseUpdateManager
{
    void ScheduleUpdate(int rowId, string column, string newValue);

    /// <summary>Записать накопленное сразу (например, при закрытии окна).</summary>
    void FlushNow();
}
