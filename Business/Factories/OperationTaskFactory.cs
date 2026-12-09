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
                List<IExecuteOperation> selected = [];
                selectTasks(selected);
                await RunAsync(SortByOrder(selected));
            }
            finally
            {
                _tasksMap = null;
            }
        }

        /// <summary>
        /// Порядок выполнения задаётся <see cref="TaskAttribute.Order"/> (по возрастанию),
        /// а не порядком флажков в окне: например, наценка должна идти после переноса цен.
        /// Повторы убираются, сохранение добавляется в конце отдельно.
        /// </summary>
        internal static List<IExecuteOperation> SortByOrder(IEnumerable<IExecuteOperation> tasks) =>
            tasks
                .Where(t => GetAttribute(t)?.Name != SaveTaskName)
                .Distinct()
                .OrderBy(t => GetAttribute(t)?.Order ?? int.MaxValue)
                .ToList();

        private static TaskAttribute? GetAttribute(IExecuteOperation task) =>
            task.GetType().GetCustomAttribute<TaskAttribute>();

        private const string SaveTaskName = "SavePackages";

        private async Task RunAsync(List<IExecuteOperation> tasksToRun)
        {
            HashSet<string> errors = [];

            logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );
            var saveTask = CreateTask(SaveTaskName);
            if (saveTask != null)
                tasksToRun.Add(saveTask);
            foreach (var task in tasksToRun)
            {
                var taskName = task.GetType().Name;
                logger.LogInfo($"Start {taskName}");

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
