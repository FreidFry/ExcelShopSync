namespace Business.Extensions
{
    /// <summary>
    /// Отмена и ход выполнения для текущего запуска. Все операции перебирают строки через
    /// <see cref="ExcelPageExtensions.GetFullRowRange"/>, поэтому проверка отмены и отчёт
    /// о строках сделаны там, без изменения самих операций. Значение течёт через
    /// <see cref="AsyncLocal{T}"/>, в том числе в <c>Task.Run</c>.
    /// </summary>
    public static class RunContext
    {
        private sealed record State(CancellationToken Token, Action<int, int>? OnRow);

        private static readonly AsyncLocal<State?> Current = new();

        public static bool IsActive => Current.Value != null;

        /// <param name="onRow">Вызывается с (пройдено строк, всего строк) текущего листа.</param>
        public static IDisposable Begin(CancellationToken token, Action<int, int>? onRow = null)
        {
            var previous = Current.Value;
            Current.Value = new State(token, onRow);
            return new Scope(previous);
        }

        public static void ThrowIfCancellationRequested() =>
            Current.Value?.Token.ThrowIfCancellationRequested();

        internal static IEnumerable<int> Track(IEnumerable<int> rows, int count)
        {
            var state = Current.Value;
            if (state == null)
                return rows;
            return Iterate(rows, count, state);
        }

        private static IEnumerable<int> Iterate(IEnumerable<int> rows, int count, State state)
        {
            // Не чаще ~100 обновлений на лист, чтобы не заваливать UI сообщениями.
            var step = Math.Max(1, count / 100);
            var done = 0;
            foreach (var row in rows)
            {
                state.Token.ThrowIfCancellationRequested();
                if (done % step == 0)
                    state.OnRow?.Invoke(done, count);
                yield return row;
                done++;
            }
            state.OnRow?.Invoke(count, count);
        }

        private sealed class Scope(State? previous) : IDisposable
        {
            public void Dispose() => Current.Value = previous;
        }
    }
}
