using System.Diagnostics;
using Core.Interfaces.Common;
using Localization;
using Ui.Interfaces;

namespace Ui.Services
{
    public class GuideService(IDialogService dialogService, ILocalizationService localizationService, ILogger logger) : IGuideService
    {
        public Task Open()
        {
            var psi = new ProcessStartInfo()
            {
                FileName = FindPage("Guid"),
                UseShellExecute = true,
            };
            try
            {
                Process.Start(psi);
            }
            catch
            {
                dialogService.ShowDefaultDialogAsync(
                    localizationService.GetErrorString("ActionFailedTitle"),
                    string.Format(localizationService.GetErrorString("GuideNotOpened"), psi.FileName)
                );
                logger.LogError(
                    $"Guide files not found. (maybe moved or delete) exist status: {psi.FileName} {File.Exists(psi.FileName)}"
                );
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Страница справки из папки <c>Web</c>: <c>имя.культура.html</c>, для языка без перевода — английская <c>имя.html</c>.
        /// </summary>
        internal static string FindPage(string fileName, string subfolder = "")
        {
            // AppContext.BaseDirectory у релиза (один файл с распаковкой) — временная папка, а справка лежит рядом с exe.
            // Под dotnet (запуск dll, тесты) наоборот: процесс — сам dotnet, и справка есть только в BaseDirectory.
            var besideExe = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? "", "Web");
            var web = Directory.Exists(besideExe) ? besideExe : Path.Combine(AppContext.BaseDirectory, "Web");
            var fileDirectory = Path.Combine(web, subfolder);
            var path = Path.Combine(fileDirectory, $"{fileName}.{Loc.Instance.Culture.Name}.html");
            var baseFile = Path.Combine(fileDirectory, $"{fileName}.html");

            return File.Exists(path) ? path : baseFile;
        }
    }
}
