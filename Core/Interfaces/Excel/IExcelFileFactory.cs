namespace Core.Interfaces.Excel
{
    public interface IExcelFileFactory
    {
        IExcelFile Create(string path);

        /// <summary>Назначает файлу магазин и сопоставляет колонки по его шаблону.</summary>
        void AssignShop(IExcelFile file, string shopName);
    }
}
