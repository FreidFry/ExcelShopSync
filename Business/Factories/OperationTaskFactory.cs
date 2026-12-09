using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Business.Extensions;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;

namespace Business.Factories
{
    public class OperationTaskFactory(
        IEnumerable<IExecuteOperation> executeOperations,
        ILocalizationService localizationService,
        ILogger logger,
        IDialogService dialogService
    ) : IOperationTaskFactory
    {
        private readonly Dictionary<string, IExecuteOperation> _tasksMap =
            executeOperations
                .Select(t => new { Task = t, Attr = t.GetType().GetCustomAttribute<TaskAttribute>() })
                .Where(x => x.Attr != null)
                .OrderByDescending(x => x.Attr!.Order)
                .ToDictionary(x => x.Attr!.Name, x => x.Task);

        public IExecuteOperation? CreateTask(string taskName) =>
            _tasksMap.TryGetValue(taskName, out var task) ? task : null;

        public async Task ExecuteOperations(Visual parent)
        {
            List<IExecuteOperation> tasksToRun = [];
            tasksToRun.AddOperationTask(parent, this);
            await RunAsync(tasksToRun);
        }

        public async Task ExecuteOperations(List<string> tasks)
        {
            List<IExecuteOperation> tasksToRun = [];
            tasksToRun.AddOperationTask(tasks, this);
            await RunAsync(tasksToRun);
        }

        private async Task RunAsync(List<IExecuteOperation> tasksToRun)
        {
            HashSet<string> errors = [];

            logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );
            var saveTask = CreateTask("SavePackages");
            if (saveTask != null)
                tasksToRun.Add(saveTask);
            foreach (var task in tasksToRun)
            {
                var taskName = task.GetType().Name;
                logger.LogInfo($"Start {taskName}");

                // Операции живут дольше одного запуска, поэтому ошибки прошлого
                // запуска нужно сбросить, иначе они покажутся снова.
                task.Errors.Clear();
                try
                {
                    await task.Execute();
                }
                catch (Exception ex)
                {
                    logger.LogError($"{taskName} failed: {ex}");
                    task.Errors.Add($"[{taskName}] {ex.Message}");
                }

                foreach (var error in task.Errors)
                    errors.Add(error);

                logger.LogInfo($"Finish {taskName}");
            }

            if (errors.Count == 0)
            {
                logger.LogInfo("Finish without errors.");
                var title = localizationService.GetMessageString("Finish");
                var msg = localizationService.GetMessageString("FinishText");
                await dialogService.ShowDefaultDialogAsync(title, msg);
            }
            else
            {
                logger.LogInfo("Finish with errors:");
                var title = localizationService.GetMessageString("FinishWithProblems");
                var msg = localizationService.GetMessageString("FinishWithProblemsText");
                foreach (var error in errors)
                    logger.LogWarning(error);
                await dialogService.ShowDefaultDialogAsync(
                    title,
                    $"{msg}\n" + string.Join("\n", errors)
                );
            }
        }

        public bool HasCheckedCheckbox(Visual parent)
        {
            foreach (var child in parent.GetVisualChildren())
            {
                switch (child)
                {
                    case CheckBox { IsChecked: true }:
                    case not null when HasCheckedCheckbox(child):
                        return true;
                }
            }
            return false;
        }

        public bool HasCheckedCheckbox(int count)
        {
            return count > 0;
        }
    }
}
