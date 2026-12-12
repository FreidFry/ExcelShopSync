using Core.Interfaces.Excel;

namespace Core.Interfaces.Operations
{
    public interface IFetchProductBase
    {
        void FetchAllProducts(IExcelFile file, IReadOnlySet<string> columns);
    }
}
