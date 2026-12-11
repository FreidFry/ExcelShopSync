using System.Text.RegularExpressions;
using Core.Consts;
using Core.Entity;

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
            };

        // Второй товар в строке: в прежних прайс-листах он назывался комплектом.
        private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> SetTemplate =
            new Dictionary<string, IReadOnlyList<string>>
            {
                [ConstColumn.Article] = ["ArticleComplect", "Артикул комплекта", "Артикул комплекту"],
                [ConstColumn.Price] = ["PriceComplect", "Цена комплекта", "Ціна комплекту"],
                [ConstColumn.Quantity] = ["QuantityComplect", "Количество комплекта", "Кількість комплекту"],
                [ConstColumn.Availability] = ["AvailabilityComplect", "Наличие комплекта", "Наявність комплекту"],
            };

        // Название → (логическая колонка, второй ли это товар, предпочтение).
        private static readonly Dictionary<string, (string Column, bool IsSet, int Rank)> Names = new[]
        {
            (Columns: Template, IsSet: false),
            (Columns: SetTemplate, IsSet: true),
        }
            .SelectMany(t =>
                t.Columns.SelectMany(pair => pair.Value.Select((name, rank) => (Name: Normalize(name), pair.Key, t.IsSet, Rank: rank)))
            )
            .ToDictionary(x => x.Name, x => (x.Key, x.IsSet, x.Rank));

        [GeneratedRegex(@"\s+")]
        private static partial Regex Spaces();

        // Перед единицей нужен разделитель: иначе обрезались бы обычные слова.
        [GeneratedRegex(@"[\s,.(\[]+(грн|uah|₴|шт)\.?[)\]]?$")]
        private static partial Regex Unit();

        /// <summary>Стандартный заголовок: встречается в любом прайс-листе, поэтому магазин по нему не узнать.</summary>
        public static bool IsStandard(string header) => Names.ContainsKey(Normalize(header));

        /// <summary>Известные заголовки строки; пусто, если их нет.</summary>
        public static List<HeaderCell> FindHeaders(IEnumerable<(string Text, int Column)> row)
        {
            List<HeaderCell> found = [];
            foreach (var (text, column) in row)
                if (Names.TryGetValue(Normalize(text), out var name))
                    found.Add(new HeaderCell(column, name.Column, name.IsSet, name.Rank));
            return found;
        }

        /// <summary>
        /// Делит колонки шапки между артикулами: колонка относится к ближайшему артикулу слева,
        /// а если слева его нет — к первому.
        /// </summary>
        public static List<ColumnPair> BuildPairs(IReadOnlyCollection<HeaderCell> headers)
        {
            List<(HeaderCell Header, ColumnPair Pair)> articles =
            [
                .. headers
                    .Where(h => h.Name == ConstColumn.Article)
                    .OrderBy(h => h.Column)
                    .Select(h => (h, new ColumnPair { Article = h.Column })),
            ];

            // Лучшее название пишется последним.
            foreach (var header in headers.OrderByDescending(h => h.Rank).ThenByDescending(h => h.Column))
            {
                var own = articles.FindAll(a => a.Header.IsSet == header.IsSet);
                if (own.Count == 0)
                    continue;
                var index = own.FindLastIndex(a => a.Header.Column < header.Column);
                var pair = own[Math.Max(index, 0)].Pair;
                switch (header.Name)
                {
                    case ConstColumn.Price:
                        pair.Price = header.Column;
                        break;
                    case ConstColumn.Quantity:
                        pair.Quantity = header.Column;
                        break;
                    case ConstColumn.Availability:
                        pair.Availability = header.Column;
                        break;
                }
            }

            // При повторе артикула выигрывает первый, поэтому пара без значений не должна опережать полную.
            return [.. articles.Select(a => a.Pair).OrderByDescending(p => p.HasValues)];
        }

        private static string Normalize(string header)
        {
            var text = Spaces().Replace(header, " ").Trim().TrimEnd(':', '*', ' ').ToLowerInvariant();
            return Unit().Replace(text, string.Empty);
        }
    }
}
