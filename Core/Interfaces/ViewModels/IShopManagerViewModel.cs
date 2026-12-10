namespace Core.Interfaces.ViewModels
{
    public interface IShopManagerViewModel
    {
        /// <summary>Магазин, открытый в окне; присваивание открывает его шаблон.</summary>
        string? SelectedShop { get; set; }

        /// <summary>Есть несохранённые правки.</summary>
        bool HasChanges { get; }

        /// <summary>Спрашивает имя и создаёт шаблон с этими заголовками; <c>false</c> — пользователь отказался.</summary>
        Task<bool> CreateShopFromHeadersAsync(IReadOnlyCollection<string> headers);

        /// <summary>Предлагает сохранить правки (перед закрытием окна); ответ «нет» их отбрасывает.</summary>
        Task OfferSaveAsync();
    }
}
