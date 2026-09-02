using Core.Interfaces.Excel;

namespace Core.Interfaces.Common
{
    public interface ILanguageIdentifier
    {
        string DetectLanguage(List<IExcelSheet> sheets);
        string IdentifyLanguage(string text);
    }
}
