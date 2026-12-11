using Core.Interfaces.Common;
using Ui.Interfaces;
using Ui.Utils;

namespace Ui.Factories;

public class UpdateManagerFactory(
    ILocalizationService localizationService,
    IConfigurationManager configurationManager,
    ILogger logger,
    IDialogService dialogService,
    IWindowPresenter windowPresenter
) : IUpdateManagerFactory
{
    public UpdateManager Create() => new(localizationService, configurationManager, logger, dialogService, windowPresenter);
}
