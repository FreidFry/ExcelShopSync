using System.Diagnostics;
using System.Globalization;
using Core.Interfaces.Common;

namespace Business.Extensions
{
    /// <summary>Длительность этапов в журнале: строки с пометкой <c>TIME</c>.</summary>
    public static class LoggerTimingExtensions
    {
        /// <summary>Пишет в журнал, сколько прошло до <c>Dispose</c>, — и тогда, когда этап прервала ошибка или остановка.</summary>
        /// <param name="onDone">Кому ещё нужна длительность.</param>
        public static IDisposable MeasureTime(this ILogger logger, string stage, Action<TimeSpan>? onDone = null) =>
            new Measurement(logger, stage, onDone);

        public static void LogTime(this ILogger logger, string stage, TimeSpan time) =>
            logger.LogInfo(string.Create(CultureInfo.InvariantCulture, $"TIME {time.TotalSeconds,8:0.000} s  {stage}"));

        /// <summary>Имя и размер файла: от размера зависит, много это или мало.</summary>
        public static string DescribeFile(string path)
        {
            var info = new FileInfo(path);
            return info.Exists
                ? string.Create(CultureInfo.InvariantCulture, $"\"{info.Name}\" ({info.Length / 1048576d:0.00} MB)")
                : $"\"{info.Name}\"";
        }

        private sealed class Measurement(ILogger logger, string stage, Action<TimeSpan>? onDone) : IDisposable
        {
            private readonly long _start = Stopwatch.GetTimestamp();

            public void Dispose()
            {
                var time = Stopwatch.GetElapsedTime(_start);
                logger.LogTime(stage, time);
                onDone?.Invoke(time);
            }
        }
    }
}
