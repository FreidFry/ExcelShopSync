namespace Core.Interfaces.DataBase;

/// <summary>Перенос связей из базы прежних версий программы.</summary>
public interface IProductLinkImporter
{
    /// <summary>
    /// Добавляет связи из файла к текущим; уже имеющиеся не меняются.
    /// <c>null</c> — в файле нет связей старого образца.
    /// </summary>
    LinksImportResult? ImportFile(string path);
}
