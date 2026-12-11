using Core.Interfaces.Excel;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;

namespace Ui.ModelView.Models
{
    /// <summary>Файл, к которому подошли несколько магазинов, и выбор пользователя.</summary>
    /// <param name="kind">Подпись: файл для обновления или источник.</param>
    /// <param name="notShop">Пункт «это не магазин»; <c>null</c> — такого пункта нет.</param>
    public partial class ShopChoice(IExcelFile file, string kind, string? notShop = null) : ViewModelBase
    {
        public IExcelFile File => file;
        public string FileName => file.FileName;
        public string FilePath => file.FileLocation;
        public string Kind => kind;

        public IReadOnlyList<string> Options { get; } =
            notShop == null ? [.. file.ShopCandidates] : [.. file.ShopCandidates, notShop];

        /// <summary>Выбранный пункт. Заранее ничего не выбрано: случайное «ОК» записало бы данные не в те колонки.</summary>
        [Reactive]
        public partial string? Selected { get; set; }

        /// <summary>Выбранный магазин; <c>null</c> — не выбран или файл не магазина.</summary>
        public string? Shop => Selected == notShop ? null : Selected;
    }
}
