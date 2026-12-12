namespace Ui.Interfaces;

public interface IFileDetailsService
{
    /// <summary>Показывает окно со сведениями о файле; если файл не открылся — сообщение об ошибке.</summary>
    /// <param name="showData">Сразу открыть данные файла, где отмечают колонки прайс-листа.</param>
    Task ShowAsync(string path, bool showData = false);
}
