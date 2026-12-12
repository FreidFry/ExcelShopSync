using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using LocalDataBaseModule.Legacy;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Data
{
    /// <summary>
    /// Готовит базу к работе: создаёт её, обновляет таблицы или заменяет базу прежних версий
    /// новой с теми же связями.
    /// </summary>
    public class DbCreateManager(LinksDatabase database, ILogger logger) : IDataBaseInitializer
    {
        public void InitializeDatabase()
        {
            if (File.Exists(database.FilePath) && UpdateExisting())
                return;
            CreateNew();
        }

        /// <returns><c>false</c> — база создана не этой версией: её нужно заменить.</returns>
        private bool UpdateExisting()
        {
            using var context = database.CreateContext();
            if (!context.Database.GetAppliedMigrations().Any())
                return false;

            // Migrate берёт блокировку, даже когда обновлять нечего; если программу закроют,
            // не дав её снять, следующий запуск будет ждать вечно.
            if (context.Database.GetPendingMigrations().Any())
                context.Database.Migrate();
            return true;
        }

        private void CreateNew()
        {
            var oldLinks = File.Exists(database.FilePath) ? LegacyLinksReader.Read(database.FilePath) : null;
            var backupPath = Path.Combine(
                Path.GetDirectoryName(database.FilePath)!,
                $"Products.old-{DateTime.Now:yyyyMMdd-HHmmss}.db"
            );

            database.Replace(
                backupPath,
                context =>
                {
                    context.Database.Migrate();
                    if (oldLinks == null)
                        return;
                    var result = LegacyLinksImporter.Merge(context, oldLinks);
                    logger.LogInfo($"Old links imported: {result.Products} products, {result.Articles} shop articles.");
                }
            );
            logger.LogInfo($"Links database created: {database.FilePath}.");
        }
    }
}
