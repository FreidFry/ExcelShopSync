using Avalonia.Threading;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using LocalDataBaseModule.Extensions;
using LocalDataBaseModule.Persistance;
using Microsoft.Data.Sqlite;
using Timer = System.Timers.Timer;

namespace LocalDataBaseModule.Data;

public class SqliteUpdateManager(ISqliteDbContext dbContext, IDialogService dialogService)
    : IDatabaseUpdateManager
{
    private readonly IDbCommandWrapper _cmd = dbContext.CreateCommand();
    private readonly object _lock = new();
    private readonly Dictionary<(int RowId, string Column), string> _pendingChanges = new();
    private Timer? _timer;

    public void ScheduleUpdate(int rowId, string column, string newValue)
    {
        lock (_lock)
        {
            _pendingChanges[(rowId, column)] = newValue;

            _timer?.Stop();
            _timer?.Dispose();
            _timer = new Timer(5000);
            // Соединение SQLite не потокобезопасно: запись выполняется в UI-потоке,
            // как и остальные обращения к БД.
            _timer.Elapsed += (_, _) => Dispatcher.UIThread.Post(Flush);
            _timer.AutoReset = false;
            _timer.Start();
        }
    }

    public void FlushNow()
    {
        Flush();
    }

    private void Flush()
    {
        Dictionary<(int, string), string> changesCopy;
        lock (_lock)
        {
            if (_pendingChanges.Count == 0)
                return;
            changesCopy = new Dictionary<(int, string), string>(_pendingChanges);
            _pendingChanges.Clear();
        }

        foreach (var ((rowId, column), value) in changesCopy)
        {
            try
            {
                var updateQuery =
                    $"UPDATE \"{Enums.Tables.ProductShopMapping}\" SET \"{column.Replace("\"", "\"\"")}\" = @val WHERE Id = @id;";
                _cmd.SetCommandText(updateQuery);

                _cmd.ClearParameters();
                _cmd.AddParametersWithValue("@val", value.Trim());
                _cmd.AddParametersWithValue("@id", rowId);

                _cmd.ExecuteNonQuery();
            }
            catch (SqliteException ex)
            {
                new ErrorHelper(dialogService).ShowError(ex.Message);
            }
        }
    }
}
