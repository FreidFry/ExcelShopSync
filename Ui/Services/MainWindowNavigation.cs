using Core.Enums;
using Ui.Interfaces;
using Ui.Windows;
using WPFAboutF4Labs;

namespace Ui.Services;

public class MainWindowNavigation(IWindowPresenter windowPresenter) : IMainWindowNavigation
{
    public void ShowSettings() => windowPresenter.Show(windowPresenter.Create<SettingWindow>());

    public void ShowEditLoadFiles(FileTagEnum tab)
    {
        var window = windowPresenter.Create<EditLoadFilesWindow>();
        window.SelectTab(tab);
        windowPresenter.Show(window);
    }

    public void ShowDatabaseViewer() =>
        windowPresenter.Show(windowPresenter.Create<ProductLinksWindow>());

    public void ShowAbout() => windowPresenter.Show(windowPresenter.Create<F4LabsAboutWindow>());
}
