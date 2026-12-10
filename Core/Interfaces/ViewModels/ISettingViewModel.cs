using Avalonia.Platform.Storage;

namespace Core.Interfaces.ViewModels;

public interface ISettingViewModel
{
    /// <summary>Провайдер файлового диалога окна — нужен для выбора папки БД; есть только после создания окна.</summary>
    void SetStorageProvider(IStorageProvider storageProvider);
}
