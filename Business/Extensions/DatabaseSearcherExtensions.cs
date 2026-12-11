using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;

namespace Business.Extensions
{
    public static class DatabaseSearcherExtensions
    {
        /// <summary>
        /// Прерывает запуск, если база связей не читается: иначе каждый лист дал бы ошибку,
        /// а файлы всё равно сохранились бы.
        /// </summary>
        public static void EnsureAvailable(this IDatabaseSearcher searcher, ILocalizationService localization)
        {
            try
            {
                searcher.Load();
            }
            catch (Exception ex)
            {
                var reason = ex.GetBaseException().Message;
                throw new AppException(string.Format(localization.GetErrorString("LinksDatabaseFailed"), reason), ex);
            }
        }
    }
}
