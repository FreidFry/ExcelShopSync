using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Interfaces.Common;
using Core.Operations;

namespace Ui.AppConfigs
{
    /// <summary>Что было выбрано в главном окне в прошлый раз.</summary>
    public sealed class SessionState
    {
        public List<string> Tasks { get; set; } = [];

        /// <summary>Значения настроек задач (процент наценки и т.п.) по имени операции.</summary>
        public Dictionary<string, string> TaskValues { get; set; } = [];

        /// <summary>Прежнее место процента наценки: только для чтения файлов старых версий.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? IncreasePercent { get; set; }

        public List<string> TargetPaths { get; set; } = [];
        public List<string> SourcePaths { get; set; } = [];
    }

    /// <summary>
    /// Хранит <see cref="SessionState"/> в session.json рядом с settings.json.
    /// Отдельно от настроек: сохранение настроек вызывает переинициализацию базы,
    /// а выбор задач и файлов меняется на каждом запуске.
    /// </summary>
    public class SessionStateStore(IAppPathsProvider paths, ILogger logger)
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private string FilePath => Path.Combine(paths.AppStorageRootPath, "session.json");

        public SessionState Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new SessionState();
                var state =
                    JsonSerializer.Deserialize<SessionState>(File.ReadAllText(FilePath), JsonOptions)
                    ?? new SessionState();
                if (state.IncreasePercent != null)
                    state.TaskValues.TryAdd(OperationIds.IncreasePrices, state.IncreasePercent);
                return state;
            }
            catch (Exception ex)
            {
                // Повреждённый файл не должен мешать запуску: просто начинаем с чистого выбора.
                logger.LogError($"Session state not loaded: {ex.Message}");
                return new SessionState();
            }
        }

        public void Save(SessionState state)
        {
            try
            {
                Directory.CreateDirectory(paths.AppStorageRootPath);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(state, JsonOptions));
            }
            catch (Exception ex)
            {
                logger.LogError($"Session state not saved: {ex.Message}");
            }
        }
    }
}
