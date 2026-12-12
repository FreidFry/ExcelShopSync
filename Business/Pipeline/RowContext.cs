using Business.Extensions;
using Core.Entity;

namespace Business.Pipeline
{
    /// <summary>Строка целевого файла. Артикул и товар ищутся один раз — для всех задач и отчёта.</summary>
    public sealed class RowContext(SheetContext sheet, int number)
    {
        private bool _articleRead;
        private string? _article;
        private bool _productFound;
        private Product? _product;

        public SheetContext Sheet => sheet;

        /// <summary>Номер строки на листе.</summary>
        public int Number => number;

        /// <summary>Артикул магазина; <c>null</c> — строка не товар.</summary>
        public string? Article
        {
            get
            {
                if (!_articleRead)
                {
                    _article = sheet.ArticleColumn > 0 ? sheet.Worksheet.GetArticle(number, sheet.ArticleColumn) : null;
                    _articleRead = true;
                }
                return _article;
            }
        }

        /// <summary>Товар из источников; <c>null</c> — не найден или в строке нет артикула.</summary>
        public Product? Product
        {
            get
            {
                if (!_productFound)
                {
                    _product = Article is { } article ? sheet.FindProduct(article) : null;
                    _productFound = true;
                }
                return _product;
            }
        }
    }
}
