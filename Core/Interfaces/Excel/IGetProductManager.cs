namespace Core.Interfaces.Excel
{
    public interface IGetProductManager
    {
        /// <param name="columns">Колонки (<see cref="Consts.ConstColumn"/>), которые нужны выбранным задачам: остальные не читаются.</param>
        void FetchAllProducts(IReadOnlySet<string> columns);
    }
}
