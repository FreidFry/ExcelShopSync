namespace Core.Attributes
{
    /// <summary>
    /// Помечает операцию синхронизации. <paramref name="name"/> — имя флага в <c>ProductProcessingOptions</c>
    /// и <c>Tag</c> чекбокса в окне; <paramref name="order"/> — порядок выполнения (не порядок галочек),
    /// например наценка должна идти после переноса цен.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class TaskAttribute(string name, int order) : Attribute
    {
        public string Name { get; } = name;
        public int Order { get; } = order;
    }
}
