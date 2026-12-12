namespace Core.Operations
{
    /// <summary>Все зарегистрированные операции: порядок в окне и порядок выполнения.</summary>
    public sealed class OperationCatalog
    {
        // Граф строится по всем операциям, а не по выбранным: иначе порядок «A → B → C» терялся бы, когда B не выбрана.
        private readonly IReadOnlyList<OperationInfo> _runOrder;

        public OperationCatalog(IEnumerable<OperationInfo> operations)
        {
            Operations = [.. operations];

            // Ошибки в описаниях должны находиться сразу при старте, а не пропажей задачи из окна.
            _runOrder = OperationGraph.Sort(Operations);

            foreach (var operation in Operations)
                foreach (var parentId in operation.ParentIds)
                    if (Find(parentId) is not { ParentIds.Count: 0 })
                        throw new InvalidOperationException(
                            $"Operation '{operation.Id}': parent '{parentId}' is missing or is a sub-operation itself."
                        );
        }

        /// <summary>В порядке регистрации — он же порядок в окне.</summary>
        public IReadOnlyList<OperationInfo> Operations { get; }

        public OperationInfo? Find(string id) => Operations.FirstOrDefault(o => o.Id == id);

        public IEnumerable<OperationInfo> SubOperations(string parentId) =>
            Operations.Where(o => o.ParentIds.Contains(parentId));

        /// <summary>
        /// Выбранные операции в порядке выполнения — по зависимостям, а не по порядку флажков.
        /// Повторы и неизвестные имена отбрасываются.
        /// </summary>
        public List<OperationInfo> InRunOrder(IEnumerable<string> ids)
        {
            var selected = ids.ToHashSet();
            return [.. _runOrder.Where(o => selected.Contains(o.Id))];
        }

        /// <summary>Операция и её обязательная зависимость, которой нет среди выбранных; <c>null</c> — всё на месте.</summary>
        public (OperationInfo Operation, OperationInfo Dependency)? FindUnselectedDependency(
            IReadOnlyCollection<OperationInfo> selected
        )
        {
            foreach (var operation in selected)
                foreach (var id in operation.DependsOn)
                    if (selected.All(o => o.Id != id))
                        return (operation, Find(id)!);
            return null;
        }
    }
}
