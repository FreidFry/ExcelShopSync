using System.Text.Json.Serialization;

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
}
