using System.Collections.Concurrent;
using Core.Entity;
using Core.Interfaces.Storage;
using Core.Reports;

namespace Business.Services.Storage
{
    /// <summary>
    /// Товары из всех источников по артикулу. При повторе артикула выигрывает первый источник,
    /// остальные копятся в <see cref="Collisions"/>.
    /// </summary>
    public class ProductStorage : IProductStorage
    {
        private ConcurrentDictionary<string, Product> Products { get; set; } = [];

        public List<Product> Collisions { get; set; } = [];

        public List<string> EmptySources { get; } = [];

        public List<SkippedRow> Skipped { get; } = [];

        public List<SkippedRow> Warnings { get; } = [];

        public IEnumerable<string> Articles => Products.Keys;

        public int AddedCount { get; private set; }

        public void AddProduct(Product product)
        {
            AddedCount++;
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
            EmptySources.Clear();
            Skipped.Clear();
            Warnings.Clear();
            AddedCount = 0;
        }

        // Заготовка отчёта о повторах: пока не реализована и не вызывается.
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
