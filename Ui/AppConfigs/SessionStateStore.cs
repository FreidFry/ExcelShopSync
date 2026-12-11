using System.Text.Json;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Operations;

namespace Ui.AppConfigs
{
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
                SafeFile.WriteAllText(FilePath, JsonSerializer.Serialize(state, JsonOptions));
            }
            catch (Exception ex)
            {
                logger.LogError($"Session state not saved: {ex.Message}");
            }
        }
    }
}
