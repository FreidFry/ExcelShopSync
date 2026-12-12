namespace Core.Interfaces.Storage
{
    public interface IFileManager
    {
        List<string> TargetPaths { get; set; }

        List<string> SourcePaths { get; set; }

        /// <summary>
        /// Только открывает файлы: магазин неоднозначных источников надо указать до чтения товаров,
        /// а читает их сам запуск.
        /// </summary>
        void OpenFiles();

        /// <summary>После запуска очищает загруженные товары и открытые книги (выбранные пути остаются).</summary>
        void ClearAfterComplete();

        Task AddSourcePathAsync();

        Task AddTargetPathAsync();
    }
}
