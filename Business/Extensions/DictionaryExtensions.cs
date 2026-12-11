using System.Diagnostics.CodeAnalysis;

namespace Business.Extensions
{
    public static class DictionaryExtensions
    {
        public static bool IsNullOrEmpty<TKey, TValue>(
            [NotNullWhen(false)] this IDictionary<TKey, TValue>? dict
        ) => dict == null || dict.Count == 0;
    }
}
