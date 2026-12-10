using Core.Entity;

namespace Core.Interfaces.Storage
{
    /// <summary>
    /// Словарь «логическая колонка → варианты заголовков». Начальные варианты — из прайс-листов,
    /// к ним добавляются названия колонок из шаблонов магазинов.
    /// </summary>
    public interface IColumnMappingStorage
    {
        public Dictionary<string, List<string>> Columns { get; }

        void AddColumn(string key, List<string> values);

        void AddColumn(string key, string value);

        void AddColumn(ShopTemplate shop);
    }
}
