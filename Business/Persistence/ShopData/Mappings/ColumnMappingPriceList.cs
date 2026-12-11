using System.Text.RegularExpressions;
using Core.Consts;

namespace Business.Persistence.ShopData.Mappings
{
    /// <summary>
    /// Известные названия колонок прайс-листа (ru / uk / en). У прайс-листа нет шаблона магазина,
    /// поэтому колонки ищутся по этим вариантам — без учёта регистра, лишних пробелов и единиц («Цена, грн»).
    /// </summary>
    public static partial class ColumnMappingPriceList
    {
        // Порядок названий — порядок предпочтения, если в строке нашлось несколько.
        private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Template =
            new Dictionary<string, IReadOnlyList<string>>
            {
                // «Код» не добавляем: часто это внутренний номер поставщика. Все товары магазина оказались бы
                // «отсутствующими», а «Снять с наличия» обнулила бы их.
                [ConstColumn.Article] =
                [
                    "Article",
                    "Артикул",
                    "Артикул товара",
                    "Артикул товару"
                ],
                [ConstColumn.Price] =
                [
                    "Price",
                    "Ціна",
                    "Цена"
                ],
                [ConstColumn.Quantity] =
                [
                    "Quantity",
                    "Количество",
                    "Кількість",
                    "Остаток",
                    "Залишок"
                ],
                [ConstColumn.Availability] =
                [
                    "Availability",
                    "Наличие",
                    "Наявність"
                ],
                [ConstColumn.ComplectArticle] =
                [
                    "ArticleComplect",
                    "Артикул комплекта",
                    "Артикул комплекту",
                ],
                [ConstColumn.ComplectPrice] =
                [
                    "PriceComplect",
                    "Цена комплекта",
                    "Ціна комплекту"
                ],
                [ConstColumn.ComplectQuantity] =
                [
                    "QuantityComplect",
                    "Количество комплекта",
                    "Кількість комплекту",
                ],
                [ConstColumn.ComplectAvailability] =
                [
                    "AvailabilityComplect",
                    "Наличие комплекта",
                    "Наявність комплекту",
                ],
            };

        // Название → (логическая колонка, предпочтение).
        private static readonly Dictionary<string, (string Column, int Rank)> Names = Template
            .SelectMany(pair => pair.Value.Select((name, rank) => (Name: Normalize(name), pair.Key, Rank: rank)))
            .ToDictionary(x => x.Name, x => (x.Key, x.Rank));

        [GeneratedRegex(@"\s+")]
        private static partial Regex Spaces();

        // Перед единицей нужен разделитель: иначе обрезались бы обычные слова.
        [GeneratedRegex(@"[\s,.(\[]+(грн|uah|₴|шт)\.?[)\]]?$")]
        private static partial Regex Unit();

        /// <summary>Стандартный заголовок: встречается в любом прайс-листе, поэтому магазин по нему не узнать.</summary>
        public static bool IsStandard(string header) => Names.ContainsKey(Normalize(header));

        /// <summary>Логическая колонка → номер; пусто, если в строке нет ни одного известного заголовка.</summary>
        /// <param name="row">Значения строки → номера колонок.</param>
        public static Dictionary<string, int> FindColumns(IReadOnlyDictionary<string, int>? row)
        {
            Dictionary<string, (int Number, int Rank)> found = [];
            foreach (var (text, number) in row ?? new Dictionary<string, int>())
            {
                if (!Names.TryGetValue(Normalize(text), out var name))
                    continue;
                if (!found.TryGetValue(name.Column, out var best) || (name.Rank, number).CompareTo((best.Rank, best.Number)) < 0)
                    found[name.Column] = (number, name.Rank);
            }
            return found.ToDictionary(pair => pair.Key, pair => pair.Value.Number);
        }

        private static string Normalize(string header)
        {
            var text = Spaces().Replace(header, " ").Trim().TrimEnd(':', '*', ' ').ToLowerInvariant();
            return Unit().Replace(text, string.Empty);
        }
    }
}
