namespace Core.Attributes
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class TaskAttribute(string name, int order) : Attribute
    {
        public string Name { get; } = name;
        public int Order { get; } = order;
    }
}
