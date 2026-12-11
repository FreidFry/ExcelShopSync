using Core.Enums;

namespace Ui.Interfaces;

public interface IMainWindowNavigation
{
    void ShowSettings();

    void ShowEditLoadFiles(FileTagEnum tab);

    void ShowDatabaseViewer();

    void ShowAbout();
}
