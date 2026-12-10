using System.Diagnostics.CodeAnalysis;

namespace Business.Extensions
{
    public static class ListExtension
    {
        public static bool IsNullOrEmpty([NotNullWhen(false)] this IList<string>? list)
        {
            return list == null || list.Count == 0;
        }
    }
}
