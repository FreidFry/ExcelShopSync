namespace Core.Interfaces.DataBase;

/// <summary>
/// Соединение с БД связей и операции над её схемой: у таблицы связей по колонке на магазин,
/// поэтому колонки создаются, переименовываются и удаляются вместе с магазинами.
/// </summary>
public interface ISqliteDbContext
{
    string? ExecuteScalar(string sql);

    void Dispose();

    IDbCommandWrapper CreateCommand();

    IDbCommandWrapper CreateCommand(string commandText);

    void ExecuteNonQuery(string sql);

    void RenameColumn(string table, string column, string newColumn);

    void DropColumn(string table, string column);

    void CreateColumn(string columnName);
}
