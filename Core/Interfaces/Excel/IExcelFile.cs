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
        string? ShopName { get; set; }
        IEnumerable<IExcelSheet> SheetList { get; }

    }
}
