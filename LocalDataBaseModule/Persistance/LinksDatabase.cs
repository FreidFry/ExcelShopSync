using Core.Interfaces.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Persistance;

/// <summary>
/// Файл базы связей: где он лежит и как его открыть. Контекст создаётся на каждое действие:
/// его нельзя делить между UI-потоком (окно связей) и фоновым (запуск задач).
/// </summary>
public sealed class LinksDatabase : IDisposable
{
    private const string DbFileName = "Products.db";

    private readonly IAppSettings _appSettings;
    private readonly ILogger _logger;
    private int _version;

    public LinksDatabase(IAppSettings appSettings, ILogger logger)
    {
        _appSettings = appSettings;
        _logger = logger;
        FilePath = GetFilePath(appSettings.DataBasePath);
        _appSettings.SettingsChanged += Move;
    }

    public string FilePath { get; private set; }

    /// <summary>Растёт при каждом изменении данных: по нему видно, что прочитанное раньше устарело.</summary>
    public int Version => Volatile.Read(ref _version);

    private string ConnectionString => new SqliteConnectionStringBuilder { DataSource = FilePath }.ToString();

    public LinksDbContext CreateContext()
    {
        var context = CreateContext(ConnectionString);
        context.SavedChanges += (_, _) => MarkChanged();
        return context;
    }

    /// <summary>
    /// Ставит на место базы новый файл. Прежняя база, если она есть, переименовывается в
    /// <paramref name="backupPath"/>; при ошибке возвращается обратно.
    /// </summary>
    /// <param name="fill">Создаёт таблицы и данные новой базы.</param>
    public void Replace(string backupPath, Action<LinksDbContext> fill)
    {
        // Собираем в стороне: если программу закроют посреди работы, прежняя база останется целой.
        var newPath = FilePath + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.Delete(newPath);
        File.Delete(newPath + "-journal");
        // Базу, которую EF создаёт сам, он переводит в режим WAL: часть данных лежит в соседних файлах,
        // а переносят её одним файлом. С готовым пустым файлом этого не происходит.
        File.Create(newPath).Dispose();

        var builder = new SqliteConnectionStringBuilder { DataSource = newPath, Pooling = false };
        using (var context = CreateContext(builder.ToString()))
            fill(context);

        Release();
        var hadFile = File.Exists(FilePath);
        if (hadFile)
            File.Move(FilePath, backupPath);
        try
        {
            File.Move(newPath, FilePath);
        }
        catch
        {
            if (hadFile)
                File.Move(backupPath, FilePath);
            throw;
        }
        MarkChanged();
    }

    private static LinksDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<LinksDbContext>().UseSqlite(connectionString).Options);

    private void MarkChanged() => Interlocked.Increment(ref _version);

    // Пул соединений держит файл открытым: без этого его нельзя переместить.
    private void Release()
    {
        using var connection = new SqliteConnection(ConnectionString);
        SqliteConnection.ClearPool(connection);
    }

    /// <summary>
    /// Переносит базу в новую папку из настроек. Если там уже есть Products.db,
    /// она не перезаписывается: приложение переключается на неё.
    /// При ошибке переноса остаётся прежняя база.
    /// </summary>
    private void Move()
    {
        var finalPath = GetFilePath(_appSettings.DataBasePath);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (string.Equals(FilePath, finalPath, comparison))
            return;

        Release();
        try
        {
            if (File.Exists(finalPath))
            {
                _logger.LogWarning($"Database already exists at {finalPath}; switching to it without moving.");
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
                if (File.Exists(FilePath))
                    File.Move(FilePath, finalPath);
                _logger.LogInfo($"Database moved to {finalPath}.");
            }
            FilePath = finalPath;
            MarkChanged();
        }
        catch (Exception ex)
        {
            _logger.LogError($"Cannot move database to {finalPath}: {ex.Message}");
            // Возвращаем прежний путь, чтобы в settings.json не попала папка без базы
            // (ConfigManager записывает файл после этого обработчика).
            _appSettings.DataBasePath = Path.GetDirectoryName(FilePath)!;
        }
    }

    private static string GetFilePath(string directory) => Path.GetFullPath(Path.Combine(directory, DbFileName));

    public void Dispose() => _appSettings.SettingsChanged -= Move;
}
