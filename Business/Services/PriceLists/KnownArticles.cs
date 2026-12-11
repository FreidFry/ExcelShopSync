using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;

namespace Business.Services.PriceLists
{
    /// <summary>Артикулы, которые могут встретиться в прайс-листе: из файлов для обновления и из базы связей.</summary>
    public class KnownArticles(
        IFileManager fileManager,
        IExcelFileFactory excelFileFactory,
        IDatabaseSearcher databaseSearcher,
        IProductLinkStore linkStore,
        ILogger logger
    )
    {
        public HashSet<string> Load()
        {
            HashSet<string> articles = [];
            // Подсказка необязательна: нечитаемый файл или база её только ослабляют.
            Try(() => articles.UnionWith(linkStore.Load([]).Select(link => link.MasterArticle)), "links");
            foreach (var path in fileManager.TargetPaths)
                Try(() => ReadFile(path, articles), Path.GetFileName(path));
            return articles;
        }

        private void ReadFile(string path, HashSet<string> articles)
        {
            var file = excelFileFactory.Create(path);
            try
            {
                if (string.IsNullOrEmpty(file.ShopName))
                    return;
                foreach (var page in file.SheetList)
                {
                    if (page.MappedHeaders?.TryGetValue(ConstColumn.Article, out var column) != true)
                        continue;
                    var worksheet = page.GetWorksheet();
                    foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
                        if (worksheet.GetArticle(row, column) is { } article)
                            articles.Add(databaseSearcher.SearchProduct(file.ShopName, article));
                }
            }
            finally
            {
                (file as IDisposable)?.Dispose();
            }
        }

        private void Try(Action action, string what)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning($"Known articles not read ({what}): {ex.Message}");
            }
        }
    }
}
