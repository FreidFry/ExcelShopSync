namespace Core.Interfaces.Excel
{
    public interface IExcelFile<TPackage, TSheet> : IExcelFile
    {
        TPackage ExcelPackage { get; set; }
        new List<IExcelSheet<TSheet>> SheetList { get; set; }
    }

    public interface IExcelFile
    {
        string FileLocation { get; set; }
        string FileName { get; set; }
        /// <summary>Магазин, определённый по заголовкам; <c>null</c> — шаблон не подошёл.</summary>
        string? ShopName { get; set; }
        IEnumerable<IExcelSheet> SheetList { get; }
    }
}
