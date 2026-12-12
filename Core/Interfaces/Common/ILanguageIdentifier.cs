using Core.Interfaces.Excel;

namespace Core.Interfaces.Common
{
    /// <summary>Определяет язык файла (<c>ru</c>/<c>uk</c>/<c>en</c>/<c>unknown</c>) по заголовкам листов.</summary>
    public interface ILanguageIdentifier
    {
        string DetectLanguage(List<IExcelSheet> sheets);
        string IdentifyLanguage(string text);
    }
}
