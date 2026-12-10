namespace Core.Operations
{
    /// <summary>Все зарегистрированные операции в порядке регистрации — он же порядок в окне.</summary>
    public sealed class OperationCatalog
    {
        public OperationCatalog(IEnumerable<OperationInfo> operations)
        {
            Operations = [.. operations];

            // Ошибки в описаниях должны находиться сразу при старте, а не пропажей задачи из окна.
            var ids = new HashSet<string>();
            foreach (var operation in Operations)
                if (!ids.Add(operation.Id))
                    throw new InvalidOperationException($"Operation '{operation.Id}' is registered twice.");

            foreach (var operation in Operations.Where(o => o.ParentId != null))
                if (Find(operation.ParentId!) is not { ParentId: null })
                    throw new InvalidOperationException(
                        $"Operation '{operation.Id}': parent '{operation.ParentId}' is missing or is a sub-operation itself."
                    );
        }

        public IReadOnlyList<OperationInfo> Operations { get; }

        public OperationInfo? Find(string id) => Operations.FirstOrDefault(o => o.Id == id);

        public IEnumerable<OperationInfo> SubOperations(string parentId) =>
            Operations.Where(o => o.ParentId == parentId);

        /// <summary>
        /// Выбранные операции в порядке выполнения — по этапам, а не по порядку флажков.
        /// Повторы и неизвестные имена отбрасываются.
        /// </summary>
        public List<OperationInfo> InRunOrder(IEnumerable<string> ids)
        {
            var selected = ids.ToHashSet();
            return [.. Operations.Where(o => selected.Contains(o.Id)).OrderBy(o => o.Phase)];
        }
    }
}
