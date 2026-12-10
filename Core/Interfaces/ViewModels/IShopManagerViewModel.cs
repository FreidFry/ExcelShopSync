using System.Collections.ObjectModel;
using Avalonia.Interactivity;

namespace Core.Interfaces.ViewModels
{
    public interface IShopManagerViewModel
    {
        ObservableCollection<string> AllShopList { get; }
        ObservableCollection<string?> ShopHeaders { get; }
        bool IsInitialized { get; set; }
        bool ShopChanged { get; set; }

        Task CreateShopAsync();
        /// <summary>Спрашивает имя и создаёт шаблон с этими заголовками; <c>false</c> — пользователь отказался.</summary>
        Task<bool> CreateShopFromHeadersAsync(IReadOnlyCollection<string> headers);
        Task DropShopAsync();
        Task GetHeadersWithFileAsync();
        Task LoadShopAsync(string shopName);
        void OnChanged(object sender, RoutedEventArgs e);
        void OnLoaded();
        Task RemoveSelectedHeadersAsync(IList<string> needRemove);
        Task RenameShopAsync();
        Task SaveShopAsync();
        /// <summary>Спрашивает о несохранённых изменениях; <c>false</c> — окно закрывать нельзя.</summary>
        Task<bool> TryCloseAsync();
    }
}
