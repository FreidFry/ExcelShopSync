namespace Core.Interfaces.DataBase;

/// <summary>Основной артикул по артикулу магазина (без связи — <c>null</c>). Сейчас не реализован и не используется.</summary>
public interface IDbGetDataManager
{
    string? GetMasterArticle(string article, string shop, string connectionString);
}
