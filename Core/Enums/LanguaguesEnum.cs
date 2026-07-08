using Core.Attributes;
using System.ComponentModel;

namespace Core.Enums
{
    public class LanguaguesEnum
    {
        public enum SupportedLanguagues
        {
            Automatic,
            [Description("Українська (Ukrainian)")]
            [LangCode("uk-UA")]
            Ukrainian,
            [Description("English")]
            [LangCode("en-US")]
            English,
            [Description("Русский (Russian)")]
            [LangCode("ru-RU")]
            Russian
        }
    }
}
