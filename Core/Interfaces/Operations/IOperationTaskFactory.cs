using Avalonia;

namespace Core.Interfaces.Operations
{
    public interface IOperationTaskFactory
    {
        IExecuteOperation? CreateTask(string taskName);

        Task ExecuteOperations(Visual parent);
        Task ExecuteOperations(List<string> tasks);

        bool HasCheckedCheckbox(Visual parent);
        bool HasCheckedCheckbox(int count);
    }
}
