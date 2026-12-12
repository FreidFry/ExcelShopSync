using Core.Entity;

namespace Core.Interfaces.Excel
{
    public interface IExcelPageFactory<T>
    {
        IExcelSheet<T> BuildPage(T worksheet);

        /// <summary>Сопоставляет колонки листа по шаблону магазина, которому принадлежит файл.</summary>
        void MapHeaders(IExcelSheet page, ShopTemplate shop);
    }
}
