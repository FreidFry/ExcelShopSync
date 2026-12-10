namespace Core.Interfaces.Storage
{
    public interface IFileManager
    {
        List<string> TargetPaths { get; set; }

        List<string> SourcePaths { get; set; }

        void InitializeAllFiles();

        /// <summary>После запуска очищает загруженные товары и открытые книги (выбранные пути остаются).</summary>
        void ClearAfterComplete();

        Task AddSourcePathAsync();

        Task AddTargetPathAsync();
    }
}
