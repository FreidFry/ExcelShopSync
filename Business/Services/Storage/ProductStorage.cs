using System.Collections.Concurrent;
using Core.Entity;
using Core.Interfaces.Storage;

namespace Business.Services.Storage
{
    public class ProductStorage : IProductStorage
    {
        private ConcurrentDictionary<string, Product> Products { get; set; } = [];

        public List<Product> Collisions { get; set; } = [];

        public void AddProduct(Product product)
        {
            if (!Products.TryAdd(product.Article, product))
                Collisions.Add(product);
        }

        public Product? FindProduct(string article)
        {
            Products.TryGetValue(article, out var product);
            return product;
        }

        public void ClearData()
        {
            Products.Clear();

            Collisions.Clear();
        }

        public Dictionary<string, List<string>> GetCollisions()
        {
            if (Collisions.Count == 0)
                return [];
            var result = new Dictionary<string, List<string>>();

            foreach (var product in Collisions)
            {
                //var strings = product.Split();
                //if (!result.ContainsKey(strings[0]))
                //    result[strings[0]] = [];
                //result[strings[0]].Add(strings[1]);
            }
            return result;
        }
    }
}
