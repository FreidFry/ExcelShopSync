using System.Runtime.CompilerServices;

namespace Core.Interfaces.Common
{
    public interface ILogger
    {
        void Log(string message, string? pref = null);

        void LogError(
            string message,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = ""
        );

        void LogInfo(string message);

        void LogWarning(
            string message,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = ""
        );
    }
}
