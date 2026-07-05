using Avalonia.Platform.Storage;

namespace Core.Interfaces.ViewModels
{
    public interface ISettingViewModel
    {
        void SetStorageProvider(IStorageProvider storageProvider);
        Task SelectDataBasePathAsync();
        Task OpenShopManagerAsync();
        Task ApplyAsync();
    }
}
