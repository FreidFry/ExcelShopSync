using Core.Interfaces.DataBase;
using LocalDataBaseModule.Wrappers;
using Microsoft.Data.Sqlite;

namespace LocalDataBaseModule.Wrappers;

public class SqliteCommandWrapper(SqliteConnection conn) : IDbCommandWrapper
{
    private readonly SqliteCommand _cmd = conn.CreateCommand();

    public void ClearParameters() => _cmd.Parameters.Clear();

    public void SetCommandText(string sql) => _cmd.CommandText = sql;
    public void AddParametersWithValue(string param, object value) => _cmd.Parameters.AddWithValue(param, value);
    public int ExecuteNonQuery()
    {
        var result = _cmd.ExecuteNonQuery();
        ClearParameters();
        return result;
    }

    public object? ExecuteScalar() => _cmd.ExecuteScalar();

    public IDataReaderWrapper ExecuteReader() => new SqliteDataReaderWrapper(_cmd.ExecuteReader());

    public void Dispose() => _cmd.Dispose();

}