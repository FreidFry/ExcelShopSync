using Business.Extensions;
using Business.Services.PriceLists;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;

namespace Business.Services.Storage
{
    /// <summary>
    /// Пути, выбранные пользователем, живут между запусками; книги и товары открываются заново
    /// на каждый запуск (<see cref="InitializeAllFiles"/>) и освобождаются после (<see cref="ClearAfterComplete"/>).
    /// </summary>
    public class FileManager(
        IFileProvider fileProvider,
        IFileStorage fileStorage,
        IProductStorage dataProduct,
        ILogger logger,
        IGetProductManager getProductManager,
        PriceListLayouts priceLists
    ) : IFileManager
    {
        public List<string> TargetPaths { get; set; } = [];

        public List<string> SourcePaths { get; set; } = [];

        public IExcelFile GetFileDetails(string path) =>
            fileProvider.FetchExcelFile([path])[0];

        public void InitializeTargetFiles()
        {
            var files = fileProvider.FetchExcelFile(TargetPaths);
            fileStorage.AddTarget(files);
        }

        public void InitializeSourceFiles()
        {
            var files = fileProvider.FetchExcelFile(SourcePaths);
            fileStorage.AddSource(files);
            foreach (var file in files)
            {
                RunContext.ThrowIfCancellationRequested();
                priceLists.Apply(file);
            }
        }

        public void InitializeAllFiles()
        {
            OpenFiles();
            LoadProducts();
        }

        public void OpenFiles()
        {
            InitializeTargetFiles();
            InitializeSourceFiles();
        }

        public void LoadProducts() => getProductManager.FetchAllProducts();

        public void ClearAfterComplete()
        {
            dataProduct.ClearData();
            fileStorage.ClearAllFiles();
            logger.LogInfo("All files cleared");
        }

        public async Task AddSourcePathAsync()
        {
            var paths = await fileProvider.PickExcelFilePaths();
            if (paths.IsNullOrEmpty())
            {
                logger.LogInfo("Sources file empty");
                return;
            }
            SourcePaths.AddRange(paths.Distinct().Except(SourcePaths));
        }

        public async Task AddTargetPathAsync()
        {
            var paths = await fileProvider.PickExcelFilePaths();
            if (paths.IsNullOrEmpty())
            {
                logger.LogError("Targets file empty");
                return;
            }
            TargetPaths.AddRange(paths.Distinct().Except(TargetPaths));
        }

        public void RemoveSourcePath(string path)
        {
            if (SourcePaths.Contains(path))
            {
                logger.LogInfo($"Remove source files path: {Path.GetFileNameWithoutExtension(path)}");
                SourcePaths.Remove(path);
            }
        }

        public void RemoveTargetPath(string path)
        {
            if (TargetPaths.Contains(path))
            {
                logger.LogInfo($"Remove target files path: {Path.GetFileNameWithoutExtension(path)}");
                TargetPaths.Remove(path);
            }
        }
    }
}
