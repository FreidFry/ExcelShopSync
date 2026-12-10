using System.ComponentModel;
using Core.Attributes;

namespace Core.Enums
{
    public class LanguaguesEnum
    {
        /// <summary>
        /// Языки интерфейса. <c>Automatic</c> — язык системы; в настройках хранится как пустой код.
        /// </summary>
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
            Russian,
        }
    }
}
