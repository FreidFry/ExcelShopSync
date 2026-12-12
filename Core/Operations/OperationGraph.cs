namespace Core.Operations
{
    /// <summary>
    /// Порядок выполнения по зависимостям, которые операции объявили в своих описаниях. Поэтому операция
    /// стороннего модуля встаёт между встроенными, а те о ней не знают.
    /// </summary>
    public static class OperationGraph
    {
        /// <exception cref="InvalidOperationException">
        /// Повтор имени, неизвестная обязательная зависимость или цикл.
        /// </exception>
        public static IReadOnlyList<OperationInfo> Sort(IReadOnlyList<OperationInfo> operations)
        {
            var previous = GetPrevious(operations);

            // Алгоритм Кана: каждый раз берём первую по регистрации операцию, у которой выполнено всё предыдущее.
            var waiting = operations.ToList();
            List<OperationInfo> sorted = [];
            HashSet<string> done = [];
            while (waiting.Count > 0)
            {
                var next =
                    waiting.Find(o => previous[o.Id].IsSubsetOf(done))
                    ?? throw new InvalidOperationException(
                        "Operations depend on each other: " + string.Join(" -> ", FindCycle(waiting[0].Id, previous, done)) + "."
                    );
                waiting.Remove(next);
                sorted.Add(next);
                done.Add(next.Id);
            }
            return sorted;
        }

        // Имя операции → имена тех, что должны выполниться раньше неё.
        private static Dictionary<string, HashSet<string>> GetPrevious(IReadOnlyList<OperationInfo> operations)
        {
            Dictionary<string, HashSet<string>> previous = [];
            foreach (var operation in operations)
                if (!previous.TryAdd(operation.Id, []))
                    throw new InvalidOperationException($"Operation '{operation.Id}' is registered twice.");

            foreach (var operation in operations)
            {
                foreach (var id in operation.DependsOn)
                    if (!previous.ContainsKey(id))
                        throw new InvalidOperationException(
                            $"Operation '{operation.Id}' depends on '{id}', which is not registered."
                        );

                previous[operation.Id].UnionWith(operation.DependsOn);
                previous[operation.Id].UnionWith(operation.RunAfter.Where(previous.ContainsKey));
                foreach (var id in operation.RunBefore.Where(previous.ContainsKey))
                    previous[id].Add(operation.Id);
            }
            return previous;
        }

        // У каждой оставшейся операции есть невыполненная предыдущая, поэтому путь назад обязательно замкнётся.
        private static IEnumerable<string> FindCycle(
            string start,
            Dictionary<string, HashSet<string>> previous,
            HashSet<string> done
        )
        {
            List<string> path = [];
            var current = start;
            while (!path.Contains(current))
            {
                path.Add(current);
                current = previous[current].First(id => !done.Contains(id));
            }
            return path.Skip(path.IndexOf(current)).Append(current).Reverse();
        }
    }
}
