using System.Globalization;

namespace Business.Services.Reports
{
    /// <summary>
    /// Ищет среди артикулов источников похожий на ненайденный: отличаются только раскладкой букв (К-100 и K-100),
    /// регистром, пробелами, видом тире или нулями впереди. На глаз такие артикулы одинаковы.
    /// </summary>
    internal sealed class SimilarArticles
    {
        // Буквы, которые в кириллице и латинице выглядят одинаково.
        private const string Cyrillic = "АВЕЁІКМНОРСТУХ";
        private const string Latin = "ABEEIKMHOPCTYX";

        private readonly Dictionary<string, string> _articles = [];

        public SimilarArticles(IEnumerable<string> articles)
        {
            foreach (var article in articles)
                if (Key(article) is { Length: > 0 } key)
                    _articles.TryAdd(key, article);
        }

        public string? Find(string article) =>
            Key(article) is { Length: > 0 } key && _articles.TryGetValue(key, out var found) && found != article ? found : null;

        private static string Key(string article) =>
            string.Concat(article.ToUpperInvariant().Where(IsVisible).Select(Normalize)).TrimStart('0');

        private static bool IsVisible(char c) =>
            !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) is not UnicodeCategory.Format;

        private static char Normalize(char c)
        {
            if (char.GetUnicodeCategory(c) is UnicodeCategory.DashPunctuation)
                return '-';
            var index = Cyrillic.IndexOf(c);
            return index < 0 ? c : Latin[index];
        }
    }
}
