using Avalonia.Platform.Storage;

namespace Core.Interfaces.ViewModels;

public interface ISettingViewModel
{
    void SetStorageProvider(IStorageProvider storageProvider);
}
