using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using LocalDataBaseModule.Wrappers;
using Microsoft.Data.Sqlite;
using static LocalDataBaseModule.Persistance.Enums;

namespace LocalDataBaseModule.Persistance;

public class SqliteDbContext : ISqliteDbContext, IDisposable
{
    private SqliteConnection _connection = null!;
    private const string DbFileName = "Products.db";

    private readonly IAppSettings _appSettings;
    private readonly ILogger _logger;
    private readonly List<string> availableColumn = [];

    public SqliteDbContext(IAppSettings appSettings, ILogger logger)
    {
        _appSettings = appSettings;
        _logger = logger;
        OpenConnection(Path.Combine(_appSettings.DataBasePath, DbFileName));
        _appSettings.SettingsChanged += MoveDb;
    }

    public void CreateColumn(string columnName)
    {
        if (availableColumn.Contains(columnName))
            return;
        using var cmd = _connection.CreateCommand();
        var sqlCheck = $"PRAGMA table_info({Tables.ProductShopMapping})";
        cmd.CommandText = sqlCheck;
        var reader = cmd.ExecuteReader();

        var exists = false;
        while (reader.Read())
        {
            if (reader.GetString(1) != columnName)
                continue; // имя колонки в 2-й колонке
            exists = true;
            availableColumn.Add(columnName);
            break;
        }
        reader.Dispose();

        if (exists)
            return;
        var sql =
            $"ALTER TABLE \"{Tables.ProductShopMapping}\" ADD COLUMN {Quote(columnName)} VARCHAR(100)";
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public void RenameColumn(string table, string column, string newColumn)
    {
        var sql = $"ALTER TABLE {Quote(table)} RENAME COLUMN {Quote(column)} TO {Quote(newColumn)}";
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void DropColumn(string table, string column)
    {
        var sql = $"UPDATE {Quote(table)} SET {Quote(column)} = NULL";
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static string Quote(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"")}\"";

    private void OpenConnection(string dbFile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbFile))!);

        _connection = new SqliteConnection($"Data Source={dbFile}");
        _connection.Open();

        using var pragma = _connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
    }

    /// <summary>
    /// Переносит базу в новую папку из настроек. Если там уже есть Products.db,
    /// она не перезаписывается: приложение переключается на неё.
    /// При ошибке переноса остаётся открытой прежняя база.
    /// </summary>
    private void MoveDb()
    {
        var currentPath = Path.GetFullPath(_connection.DataSource);
        var finalPath = Path.GetFullPath(Path.Combine(_appSettings.DataBasePath, DbFileName));
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (string.Equals(currentPath, finalPath, comparison))
            return;

        // Пул соединений держит файл открытым: без ClearPool перенос упадёт.
        SqliteConnection.ClearPool(_connection);
        _connection.Dispose();
        availableColumn.Clear();

        try
        {
            if (File.Exists(finalPath))
            {
                _logger.LogWarning($"Database already exists at {finalPath}; switching to it without moving.");
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
                File.Move(currentPath, finalPath);
                _logger.LogInfo($"Database moved to {finalPath}.");
            }
            OpenConnection(finalPath);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Cannot move database to {finalPath}: {ex.Message}");
            OpenConnection(currentPath);
            // Возвращаем прежний путь, чтобы в settings.json не попала папка без базы
            // (ConfigManager записывает файл после этого обработчика).
            _appSettings.DataBasePath = Path.GetDirectoryName(currentPath)!;
        }
    }

    public IDbCommandWrapper CreateCommand() => new SqliteCommandWrapper(_connection);

    public IDbCommandWrapper CreateCommand(string commandText)
    {
        var command = new SqliteCommandWrapper(_connection);
        command.SetCommandText(commandText);
        return command;
    }

    public string? ExecuteScalar(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }

    public void ExecuteNonQuery(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        _connection.Dispose();
        _appSettings.SettingsChanged -= MoveDb;
    }
}
