namespace Core.Interfaces.Excel
{
    public interface IExcelSheet
    {
        string SheetName { get; set; }

        Dictionary<string, int>? UnmappedHeaders { get; set; }

        Dictionary<string, int>? MappedHeaders { get; set; }
    }

    public interface IExcelSheet<T> : IExcelSheet
    {
        T Worksheet { get; set; }
    }
}
