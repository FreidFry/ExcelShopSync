using System.Collections.Concurrent;
using Core.Entity;
using Core.Interfaces.Storage;
using Core.Reports;

namespace Business.Services.Storage
{
    /// <summary>
    /// Товары из всех источников по артикулу. При повторе артикула выигрывает первый источник,
    /// остальные отдаёт <see cref="FindRepeats"/>.
    /// </summary>
    public class ProductStorage : IProductStorage
    {
        private ConcurrentDictionary<string, Product> Products { get; set; } = [];

        private readonly Dictionary<string, List<Product>> _repeats = [];

        public List<string> EmptySources { get; } = [];

        public List<SkippedRow> Skipped { get; } = [];

        public List<SkippedRow> Warnings { get; } = [];

        public IEnumerable<string> Articles => Products.Keys;

        public int AddedCount { get; private set; }

        public void AddProduct(Product product)
        {
            AddedCount++;
            if (Products.TryAdd(product.Article, product))
                return;
            if (!_repeats.TryGetValue(product.Article, out var repeats))
                _repeats[product.Article] = repeats = [];
            repeats.Add(product);
        }

        public Product? FindProduct(string article)
        {
            Products.TryGetValue(article, out var product);
            return product;
        }

        public IReadOnlyList<Product> FindRepeats(string article) => _repeats.GetValueOrDefault(article) ?? [];

        public void ClearData()
        {
            Products.Clear();

            _repeats.Clear();
            EmptySources.Clear();
            Skipped.Clear();
            Warnings.Clear();
            AddedCount = 0;
        }
    }
}
