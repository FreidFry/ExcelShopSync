namespace Ui.Interfaces;

public interface IFileDetailsService
{
    /// <summary>Показывает окно со сведениями о файле; если файл не открылся — сообщение об ошибке.</summary>
    Task ShowAsync(string path);
}
