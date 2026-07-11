namespace Core.Interfaces.Excel
{
    public interface IExcelPageFactory<T>
    {
        IExcelSheet<T> BuildPage(T worksheet);
    }
}
