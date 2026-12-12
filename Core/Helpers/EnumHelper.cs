using System.Reflection;
using Core.Attributes;
using Core.Enums;

namespace Core.Helpers
{
    public static class EnumHelper
    {
        public static T[] GetEnums<T>()
        {
            return (T[])Enum.GetValues(typeof(T));
        }

        public static string GetLangCode(this LanguaguesEnum.SupportedLanguagues value)
        {
            var field = value.GetType().GetField(value.ToString());
            var attr = field?.GetCustomAttribute<LangCodeAttribute>();
            return attr?.Code ?? string.Empty;
        }

        /// <summary>Язык по коду культуры; неизвестный или пустой код даёт <c>Automatic</c>.</summary>
        public static LanguaguesEnum.SupportedLanguagues GetEnumValueFromAttribute(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                foreach (var field in typeof(LanguaguesEnum.SupportedLanguagues).GetFields())
                {
                    var attribute = field.GetCustomAttribute<LangCodeAttribute>();
                    if (attribute != null && attribute.Code == value)
                        return (LanguaguesEnum.SupportedLanguagues)field.GetValue(null)!;
                }
            return default!;
        }
    }
}
