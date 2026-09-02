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
        Task DropShopAsync();
        Task GetHeadersWithFileAsync();
        Task LoadShopAsync(string shopName);
        void OnChanged(object sender, RoutedEventArgs e);
        void OnLoaded();
        Task RemoveSelectedHeadersAsync(IList<string> needRemove);
        Task RenameShopAsync();
        Task SaveShopAsync();
        Task<bool> TryCloseAsync();
    }
}
