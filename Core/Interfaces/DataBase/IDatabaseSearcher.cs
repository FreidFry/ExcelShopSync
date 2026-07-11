namespace Core.Interfaces.DataBase;

public interface IDatabaseSearcher
{
    string SearchProduct(string shopName, string productName);
}
