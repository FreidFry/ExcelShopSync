namespace Core.Interfaces.Storage
{
    public interface IFileManager
    {
        List<string> TargetPaths { get; set; }

        List<string> SourcePaths { get; set; }

        void InitializeAllFiles();

        void ClearAfterComplete();

        Task AddSourcePathAsync();

        Task AddTargetPathAsync();
    }
}
