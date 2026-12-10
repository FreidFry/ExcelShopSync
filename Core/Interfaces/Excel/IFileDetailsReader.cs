using Core.Entity;

namespace Core.Interfaces.Excel
{
    public interface IFileDetailsReader
    {
        /// <summary>Открывает файл, описывает его листы и сразу закрывает. Ошибки открытия пробрасываются.</summary>
        FileDetails Read(string path);
    }
}
