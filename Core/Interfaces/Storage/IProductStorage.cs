using Core.Entity;

namespace Core.Interfaces.Storage
{
    public interface IProductStorage
    {
        void ClearData();
        void AddProduct(Product product);
    }
}
