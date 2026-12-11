using Business.Extensions.Dependency;
using Business.Services.Storage;
using Core.Interfaces.Common;
using Core.Operations;
using Core.Properties;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using global::Ui.AppConfigs;
using global::Ui.ModelView.Models.Tasks;
using global::Ui.ModelView.View;

namespace Tests
{
    /// <summary>Список задач главного окна с настоящими описаниями операций.</summary>
    internal static class TestTasks
    {
        public static OperationCatalog Catalog()
        {
            var services = new ServiceCollection();
            services.AddOperations();
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<OperationCatalog>();
        }

        public static TaskList Create(ProductProcessingOptions? options = null)
        {
            options ??= new ProductProcessingOptions();
            return new TaskList(Catalog(), options, [new MarkupEditor(options, null!, null!)]);
        }

        public static MainViewModel CreateMain(
            SessionStateStore store,
            FileManager files,
            ProductProcessingOptions? options = null,
            IDialogService? dialogs = null
        ) =>
            new(files, null!, null!, null!, new LocalizationService(), dialogs!, null!, null!, Create(options), store, null!, null!, null!);

        public static void Check(this TaskList tasks, string id, bool value = true) =>
            tasks.Find(id)!.IsChecked = value;
    }
}
