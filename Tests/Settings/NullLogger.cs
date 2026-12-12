using Core.Interfaces.Common;

namespace Tests.Settings
{
    internal sealed class NullLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Log(string message, string? pref = null) { }

        public void LogError(string message, string member = "", string file = "") =>
            Errors.Add(message);

        public void LogInfo(string message) { }

        public void LogWarning(string message, string member = "", string file = "") { }
    }
}
