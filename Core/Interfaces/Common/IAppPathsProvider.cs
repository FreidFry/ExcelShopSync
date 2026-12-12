namespace Core.Interfaces.Common
{
    public interface IAppPathsProvider
    {
        string AppStorageRootPath { get; }
        string SettingsFilePath { get; }
        string ShopDirectoryPath { get; }
    }
}
