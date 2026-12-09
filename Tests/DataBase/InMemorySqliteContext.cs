using Core.Interfaces.DataBase;
using LocalDataBaseModule.Wrappers;
using Microsoft.Data.Sqlite;

namespace Tests.DataBase
{
    /// <summary>ISqliteDbContext поверх готового соединения (обычно in-memory) для тестов.</summary>
    internal sealed class InMemorySqliteContext(SqliteConnection connection) : ISqliteDbContext
    {
        public IDbCommandWrapper CreateCommand() => new SqliteCommandWrapper(connection);

        public IDbCommandWrapper CreateCommand(string commandText)
        {
            var command = new SqliteCommandWrapper(connection);
            command.SetCommandText(commandText);
            return command;
        }

        public string? ExecuteScalar(string sql) => throw new NotSupportedException();
        public void ExecuteNonQuery(string sql) => throw new NotSupportedException();
        public void RenameColumn(string table, string column, string newColumn) => throw new NotSupportedException();
        public void DropColumn(string table, string column) => throw new NotSupportedException();
        public void CreateColumn(string columnName) => throw new NotSupportedException();
        public void Dispose() { }
    }
}
