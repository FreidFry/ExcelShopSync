using Core.Interfaces.Common;

namespace Tests.Settings
{
    /// <summary>Запоминает сообщения журнала.</summary>
    internal sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public void Log(string message, string? pref = null) => Messages.Add(message);

        public void LogError(string message, string member = "", string file = "") => Messages.Add("ERROR: " + message);

        public void LogInfo(string message) => Messages.Add(message);

        public void LogWarning(string message, string member = "", string file = "") => Messages.Add("WARNING: " + message);
    }
}
