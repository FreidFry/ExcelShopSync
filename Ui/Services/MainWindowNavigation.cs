using LocalDataBaseModule;
using Ui.Interfaces;
using Ui.Windows;
using WPFAboutF4Labs;

namespace Ui.Services;

public class MainWindowNavigation(IWindowPresenter windowPresenter) : IMainWindowNavigation
{
    public void ShowSettings() =>
        windowPresenter.Show(windowPresenter.Create<SettingWindow>());

    public void ShowEditLoadFiles() =>
        windowPresenter.Show(windowPresenter.Create<EditLoadFilesWindow>());

    public void ShowDatabaseViewer() =>
        windowPresenter.Show(windowPresenter.Create<DataBaseViewer>());

    public void ShowAbout() =>
        windowPresenter.Show(windowPresenter.Create<F4LabsAboutWindow>());
}
