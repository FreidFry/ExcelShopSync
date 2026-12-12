using System.Diagnostics;

namespace Business.Pipeline
{
    /// <summary>
    /// Сколько времени прохода заняла каждая задача. Задачи чередуются на каждой строке, поэтому их время копится по
    /// кусочкам. Вложенный замер вычитается из внешнего: поиск товара и ожидание ответа не приписываются той задаче,
    /// которая случайно оказалась первой. Один экземпляр на запуск, только для потока прохода.
    /// </summary>
    public class RunTimings
    {
        public const string ProductSearch = "product search";
        public const string Waiting = "waiting for answers";
        public const string Rows = "reading rows";
        public const string Report = "report";

        private readonly Dictionary<string, TimeSpan> _stages = [];
        private TimeSpan _nested;

        public IReadOnlyDictionary<string, TimeSpan> Stages => _stages;

        public T Measure<T>(string stage, Func<T> action)
        {
            var outer = _nested;
            _nested = TimeSpan.Zero;
            var start = Stopwatch.GetTimestamp();
            try
            {
                return action();
            }
            finally
            {
                var total = Stopwatch.GetElapsedTime(start);
                _stages[stage] = _stages.GetValueOrDefault(stage) + total - _nested;
                _nested = outer + total;
            }
        }

        public void Measure(string stage, Action action) =>
            Measure(
                stage,
                () =>
                {
                    action();
                    return true;
                }
            );
    }
}
