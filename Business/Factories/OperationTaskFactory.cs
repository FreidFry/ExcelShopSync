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
    public class OperationTaskFactory : IOperationTaskFactory
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILocalizationService _localizationService;
        private readonly IDialogService _dialogService;
        private readonly ILogger _logger;
        private readonly Dictionary<string, Type> _tasksMap;

        public OperationTaskFactory(
            IServiceProvider services,
            ILocalizationService localizationService,
            ILogger logger,
            IDialogService dialogService
        )
        {
            _serviceProvider = services;
            _localizationService = localizationService;
            _dialogService = dialogService;
            _logger = logger;

            var allTasks = _serviceProvider.GetServices<IExecuteOperation>();

            _tasksMap = allTasks
                .Select(t => new
                {
                    Type = t.GetType(),
                    Attr = t.GetType().GetCustomAttribute<TaskAttribute>(),
                })
                .Where(x => x.Attr != null)
                .OrderByDescending(x => x.Attr!.Order)
                .ToDictionary(x => x.Attr!.Name, x => x.Type);
        }

        public IExecuteOperation? CreateTask(string taskName)
        {
            try
            {
                _tasksMap.TryGetValue(taskName, out var taskType);
                return (IExecuteOperation?)_serviceProvider.GetRequiredService(taskType!);
            }
            catch
            {
                return null;
            }
        }

        public async Task ExecuteOperations(Visual parent)
        {
            HashSet<string> errors = [];

            List<IExecuteOperation> tasksToRun = [];
            tasksToRun.AddOperationTask(parent, this);
            _logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );
            var saveTask = CreateTask("SavePackages");
            if (saveTask != null)
                tasksToRun.Add(saveTask);
            foreach (var task in tasksToRun)
            {
                _logger.LogInfo($"Start {task.GetType().Name}");
                await task.Execute();
                if (task.Errors.Count != 0)
                    foreach (var error in task.Errors)
                        errors.Add(error);

                _logger.LogInfo($"Finish {task.GetType().Name}");
            }

            if (errors.Count == 0)
            {
                _logger.LogInfo("Finish without errors.");
                var title = _localizationService.GetMessageString("Finish");
                var msg = _localizationService.GetMessageString("FinishText");
                await _dialogService.ShowDefaultDialogAsync(title, msg);
            }
            else
            {
                _logger.LogInfo("Finish with errors:");
                var title = _localizationService.GetMessageString("FinishWithProblems");
                var msg = _localizationService.GetMessageString("FinishWithProblemsText");
                foreach (var error in errors)
                    _logger.LogWarning(error);
                await _dialogService.ShowDefaultDialogAsync(
                    title,
                    $"{msg}\n" + string.Join("\n", errors)
                );
            }
        }

        public async Task ExecuteOperations(List<string> tasks)
        {
            HashSet<string> errors = [];

            List<IExecuteOperation> tasksToRun = [];
            tasksToRun.AddOperationTask(tasks, this);
            _logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );
            var saveTask = CreateTask("SavePackages");
            if (saveTask != null)
                tasksToRun.Add(saveTask);
            foreach (var task in tasksToRun)
            {
                _logger.LogInfo($"Start {task.GetType().Name}");
                await task.Execute();
                if (task.Errors.Count != 0)
                    foreach (var error in task.Errors)
                        errors.Add(error);

                _logger.LogInfo($"Finish {task.GetType().Name}");
            }

            if (errors.Count == 0)
            {
                _logger.LogInfo("Finish without errors.");
                var title = _localizationService.GetMessageString("Finish");
                var msg = _localizationService.GetMessageString("FinishText");
                await _dialogService.ShowDefaultDialogAsync(title, msg);
            }
            else
            {
                _logger.LogInfo("Finish with errors:");
                var title = _localizationService.GetMessageString("FinishWithProblems");
                var msg = _localizationService.GetMessageString("FinishWithProblemsText");
                foreach (var error in errors)
                    _logger.LogWarning(error);
                await _dialogService.ShowDefaultDialogAsync(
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
