using Core.Interfaces.DataBase;
using Core.Interfaces.Shop;
using static LocalDataBaseModule.Persistance.Enums;

namespace LocalDataBaseModule.Data
{
    /// <summary>
    /// Создаёт таблицу связей и колонки магазинов. Колонка на каждый магазин: в строке — один товар
    /// (основной артикул) и его артикулы в разных магазинах.
    /// </summary>
    public class DbCreateManager(IShopStorage shopStorage, ISqliteDbContext sqliteDbContext)
        : IDataBaseInitializer
    {
        public void InitializeDatabase()
        {
            InitMappingTable();
            AddShopsColumnToMapping();
        }

        private void AddShopsColumnToMapping()
        {
            foreach (var shop in shopStorage.GetShopNames())
            {
                // Проверяем, есть ли колонка
                sqliteDbContext.CreateColumn(shop);
            }
        }

        private void InitMappingTable()
        {
            using var cmd = sqliteDbContext.CreateCommand();
            var sql = $"""
                CREATE TABLE IF NOT EXISTS "{Tables.ProductShopMapping}" (
                    "{MappingColumns.Id}" INTEGER PRIMARY KEY AUTOINCREMENT,
                    MasterArticle VARCHAR(100) UNIQUE NOT NULL
                );
                """;
            cmd.SetCommandText(sql);
            cmd.ExecuteNonQuery();
        }
    }
}
