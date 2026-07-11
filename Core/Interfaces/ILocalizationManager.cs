using System.Globalization;

namespace Core.Interfaces
{
    public interface ILocalizationManager
    {
        void SetCulture(string code);

        void SetCulture(CultureInfo culture);
    }
}
