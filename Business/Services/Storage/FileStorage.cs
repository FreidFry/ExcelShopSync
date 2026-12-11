using Core.Interfaces.Excel;
using Core.Interfaces.Storage;

namespace Business.Services.Storage
{
    public class FileStorage : IFileStorage
    {
        public List<IExcelFile> Target { get; } = [];

        public List<IExcelFile> Source { get; } = [];

        public void AddTarget(List<IExcelFile> files)
        {
            Target.AddRange(files);
        }

        public void AddSource(List<IExcelFile> files)
        {
            Source.AddRange(files);
        }

        public void ClearTargetFiles() => Target.Clear();

        public void ClearSourceFiles() => Source.Clear();

        public void ClearAllFiles()
        {
            // Открытая книга целиком лежит в памяти.
            foreach (var file in Target.Concat(Source))
                (file as IDisposable)?.Dispose();
            Target.Clear();
            Source.Clear();
        }
    }
}
