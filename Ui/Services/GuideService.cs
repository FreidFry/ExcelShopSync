using System.Diagnostics;
using Core.Interfaces.Common;
using Ui.Interfaces;

namespace Ui.Services
{
    public class GuideService(IDialogService dialogService, ILogger logger) : IGuideService
    {
        public Task Open()
        {
            var psi = new ProcessStartInfo()
            {
                FileName = SelectGuidePage(),
                UseShellExecute = true,
            };
            try
            {
                Process.Start(psi);
            }
            catch
            {
                dialogService.ShowDefaultDialogAsync("Error", "Cannot open guide page.");
                logger.LogError(
                    $"Guide files not found. (maybe moved or delete) exist status: {psi.FileName} {File.Exists(psi.FileName)}"
                );
            }

            return Task.CompletedTask;
        }

        // Справка лежит в Web/Guid.<культура>.html; для языка без перевода — английская Guid.html.
        private static string SelectGuidePage()
        {
            var language = Thread.CurrentThread.CurrentCulture.Name;
            const string fileName = "Guid";
            var fileDirectory = Path.Combine(AppContext.BaseDirectory, "Web");
            var path = Path.Combine(fileDirectory, $"{fileName}.{language}.html");
            var baseFile = Path.Combine(fileDirectory, $"{fileName}.html");

            return File.Exists(path) ? path : baseFile;
        }
    }
}
