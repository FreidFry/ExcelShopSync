using Business.Extensions;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;

namespace Business.Services
{
    [Task("SavePackages", 5)]
    public class SavePackages(
        IFileStorage fileStorage,
        IAppSettings appSettings,
        ILocalizationService localizationService,
        IDialogService dialogService
    ) : IExecuteOperation
    {
        public List<string> Errors { get; } = [];
        private readonly string _errorMsg = localizationService.GetErrorString("CloseWarningText");
        private readonly string _errorTitle = localizationService.GetErrorString("CloseWarning");

        public async Task Execute()
        {
            if (appSettings.CreateNewFileWhileSave)
                await Save(file => file.SavePackageAs(GetNewPath(file.FileLocation)));
            else
                await Save(file => file.SavePackage());
        }

        private async Task Save(Action<IExcelFile> action)
        {
            foreach (var file in fileStorage.Target)
            {
                var formattedText = string.Format(_errorMsg, file.FileName);
                var success = false;

                while (!success)
                {
                    try
                    {
                        action(file);
                        success = true;
                    }
                    catch
                    {
                        await dialogService.ShowStandardDialogAsWindowAsync(
                            _errorTitle,
                            formattedText
                        );
                    }
                }
            }
        }

        private static string GetNewPath(string oldPath)
        {
            var extension = Path.GetExtension(oldPath);
            var path = Path.GetDirectoryName(oldPath);
            var name = Path.GetFileNameWithoutExtension(oldPath);
            return path == null
                ? $"{name}New{extension}"
                : Path.Combine(path, $"{name}New{extension}");
        }
    }
}
