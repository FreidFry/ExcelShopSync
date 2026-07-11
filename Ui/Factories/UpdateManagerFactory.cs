using Core.Interfaces.Common;
using Ui.Interfaces;
using Ui.Utils;

namespace Ui.Factories;

public class UpdateManagerFactory(
    ILocalizationService localizationService,
    IAppSettings appSettings,
    ILogger logger,
    IDialogService dialogService
) : IUpdateManagerFactory
{
    public UpdateManager Create() => new(localizationService, appSettings, logger, dialogService);
}
