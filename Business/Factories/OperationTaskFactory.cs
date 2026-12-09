using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Business.Extensions;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Factories
{
    public class OperationTaskFactory(
        IServiceScopeFactory scopeFactory,
        ILocalizationService localizationService,
        ILogger logger,
        IDialogService dialogService
    ) : IOperationTaskFactory
    {
        // Операции создаются заново в отдельном scope на каждый запуск, чтобы их
        // состояние (Errors, кэши зависимостей) не переходило между запусками.
        private Dictionary<string, IExecuteOperation>? _tasksMap;

        private static Dictionary<string, IExecuteOperation> BuildTasksMap(
            IEnumerable<IExecuteOperation> executeOperations
        ) =>
            executeOperations
                .Select(t => new { Task = t, Attr = t.GetType().GetCustomAttribute<TaskAttribute>() })
                .Where(x => x.Attr != null)
                .OrderByDescending(x => x.Attr!.Order)
                .ToDictionary(x => x.Attr!.Name, x => x.Task);

        public IExecuteOperation? CreateTask(string taskName) =>
            _tasksMap != null && _tasksMap.TryGetValue(taskName, out var task) ? task : null;

        public Task ExecuteOperations(Visual parent) =>
            RunInScopeAsync(tasksToRun => tasksToRun.AddOperationTask(parent, this));

        public Task ExecuteOperations(List<string> tasks) =>
            RunInScopeAsync(tasksToRun => tasksToRun.AddOperationTask(tasks, this));

        private async Task RunInScopeAsync(Action<List<IExecuteOperation>> selectTasks)
        {
            using var scope = scopeFactory.CreateScope();
            _tasksMap = BuildTasksMap(scope.ServiceProvider.GetServices<IExecuteOperation>());
            try
            {
                List<IExecuteOperation> tasksToRun = [];
                selectTasks(tasksToRun);
                await RunAsync(tasksToRun);
            }
            finally
            {
                _tasksMap = null;
            }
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
