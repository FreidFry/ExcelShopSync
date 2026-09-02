namespace Core.Interfaces.Common
{
    public interface IAppPathsProvider
    {
        string UserDataDirectoryPath { get; }
        string AppStorageRootPath { get; }
        string SettingsFilePath { get; }
        string ShopDirectoryPath { get; }
    }
}
