using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using System.Text;

namespace Business.Services.Common
{
    public class LanguageIdentifier : ILanguageIdentifier
    {
        private readonly Dictionary<string, HashSet<char>> _languageChars = new()
        {
            ["ru"] = [.. "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ"],
            ["uk"] = [.. "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ"],
            ["en"] = [.. "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ"],
        };

        // Буквы, которые есть только в одном из языков: по ним язык ясен сразу, без подсчёта.
        private readonly HashSet<char> _ukrainianMarkers = [.. "ґєіїҐЄІЇ"];
        private readonly HashSet<char> _russianMarkers = [.. "ыъэёЫЪЭЁ"];

        public string DetectLanguage(List<IExcelSheet> sheets)
        {
            if (sheets == null || sheets.Count == 0)
                return "unknown";

            var sb = new StringBuilder();

            foreach (var page in sheets)
            {
                if (page.UnmappedHeaders == null || page.UnmappedHeaders.Count == 0)
                    continue;

                foreach (var header in page.UnmappedHeaders.Keys.Take(15))
                {
                    sb.Append(header).Append(' ');
                }
            }

            if (sb.Length == 0)
                return "unknown";

            return IdentifyLanguage(sb.ToString());
        }

        public string IdentifyLanguage(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "unknown";

            foreach (var ch in text)
            {
                if (_ukrainianMarkers.Contains(ch)) return "uk";
                if (_russianMarkers.Contains(ch)) return "ru";
            }

            // Маркеров нет — язык, букв которого в тексте больше. Кириллица ru/uk почти совпадает,
            // поэтому без маркеров выигрывает первый в словаре (ru).
            var bestLang = string.Empty;
            var maxCount = 0;

            foreach (var (lang, charSet) in _languageChars)
            {
                var count = text.Count(charSet.Contains);
                if (count > maxCount)
                {
                    maxCount = count;
                    bestLang = lang;
                }
            }

            return maxCount > 0 ? bestLang : "unknown";
        }
    }
}
