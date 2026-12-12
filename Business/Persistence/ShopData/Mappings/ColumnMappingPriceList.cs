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

        /// <summary>Известные заголовки строки; пусто, если их нет.</summary>
        public static List<HeaderCell> FindHeaders(IEnumerable<(string Text, int Column)> row)
        {
            List<HeaderCell> found = [];
            foreach (var (text, column) in row)
                if (Names.TryGetValue(Normalize(text), out var name))
                    found.Add(new HeaderCell(column, name.Column, name.Rank));
            return found;
        }

        /// <summary>
        /// Делит колонки шапки между артикулами; товаров в строке может быть сколько угодно. Цены, количества и наличие
        /// раскладываются независимо друг от друга, порядок колонок любой: «артикул, цена, артикул, цена»,
        /// «цена, артикул, цена, артикул» или сначала все артикулы, потом все цены.
        /// </summary>
        public static List<ColumnPair> BuildPairs(IReadOnlyCollection<HeaderCell> headers)
        {
            List<ColumnPair> pairs =
            [
                .. headers
                    .Where(h => h.Name == ConstColumn.Article)
                    .OrderBy(h => h.Column)
                    .Select(h => new ColumnPair { Article = h.Column }),
            ];
            if (pairs.Count == 0)
                return pairs;

            foreach (var values in headers.Where(h => h.Name != ConstColumn.Article).GroupBy(h => h.Name))
            {
                List<HeaderCell> cells = [.. values.OrderBy(h => h.Column)];
                foreach (var (pair, column) in MatchValuesFirst(pairs, cells) ?? MatchArticlesFirst(pairs, cells))
                    switch (values.Key)
                    {
                        case ConstColumn.Price:
                            pair.Price = column;
                            break;
                        case ConstColumn.Quantity:
                            pair.Quantity = column;
                            break;
                        case ConstColumn.Availability:
                            pair.Availability = column;
                            break;
                    }
            }

            // При повторе артикула выигрывает первый, поэтому пара без значений не должна опережать полную.
            return [.. pairs.OrderByDescending(p => p.HasValues)];
        }

        /// <summary>
        /// Значения стоят слева от своих артикулов. <c>null</c> — шапка устроена не так: вид должен совпасть целиком,
        /// иначе цена досталась бы чужому артикулу.
        /// </summary>
        private static List<(ColumnPair, int)>? MatchValuesFirst(List<ColumnPair> pairs, List<HeaderCell> cells)
        {
            if (cells[0].Column > pairs[0].Article || cells[^1].Column > pairs[^1].Article)
                return null;

            List<(ColumnPair, int)> matches = [];
            var end = pairs.Count;
            foreach (var group in cells.GroupBy(c => pairs.FindIndex(p => p.Article > c.Column)).OrderByDescending(g => g.Key))
            {
                if (MatchInOrder(pairs[group.Key..end], [.. group]) is not { } found)
                    return null;
                matches.AddRange(found);
                end = group.Key;
            }
            return matches;
        }

        /// <summary>
        /// Значения стоят справа от своих артикулов: сколько артикулов подряд, столько подряд и значений. Если числа
        /// не сходятся, значение относится к ближайшему артикулу слева, а если слева его нет — к первому.
        /// </summary>
        private static List<(ColumnPair, int)> MatchArticlesFirst(List<ColumnPair> pairs, List<HeaderCell> cells)
        {
            List<(ColumnPair, int)> matches = [];
            var start = 0;
            foreach (var group in cells.GroupBy(c => Math.Max(pairs.FindLastIndex(p => p.Article < c.Column), 0) + 1))
            {
                matches.AddRange(
                    MatchInOrder(pairs[start..group.Key], [.. group])
                        ?? [(pairs[group.Key - 1], group.MinBy(c => c.Rank)!.Column)]
                );
                start = group.Key;
            }
            return matches;
        }

        /// <summary>Первому артикулу — первая колонка, второму — вторая; <c>null</c> — их не поровну.</summary>
        private static IEnumerable<(ColumnPair, int)>? MatchInOrder(List<ColumnPair> pairs, List<HeaderCell> cells)
        {
            // У каждого товара и «Количество», и «Остаток»: берётся предпочтительное название.
            if (cells.Count != pairs.Count)
                cells = cells.FindAll(c => c.Rank == cells.Min(x => x.Rank));
            return cells.Count == pairs.Count ? pairs.Zip(cells, (pair, cell) => (pair, cell.Column)) : null;
        }

        private static string Normalize(string header)
        {
            var text = Spaces().Replace(header, " ").Trim().TrimEnd(':', '*', ' ').ToLowerInvariant();
            return Unit().Replace(text, string.Empty);
        }
    }
}
