namespace Core.Entity
{
    /// <summary>Разметка прайс-листа: где на каких листах артикулы и цены. Указывает пользователь.</summary>
    public class PriceListLayout
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>Имя файла без цифр: у следующего прайса того же поставщика обычно меняется только дата.</summary>
        public string FileKey { get; set; } = string.Empty;

        /// <summary>Листы без разметки сюда не попадают — они читаются по заголовкам.</summary>
        public List<SheetLayout> Sheets { get; set; } = [];
    }
}
