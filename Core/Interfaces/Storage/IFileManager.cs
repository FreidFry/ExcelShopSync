namespace Core.Interfaces.Storage
{
    public interface IFileManager
    {
        List<string> TargetPaths { get; set; }

        List<string> SourcePaths { get; set; }

        /// <summary>Открывает файлы и сразу читает товары, без выбора магазина.</summary>
        void InitializeAllFiles();

        /// <summary>Только открывает файлы: магазин неоднозначных источников надо указать до чтения товаров.</summary>
        void OpenFiles();

        /// <summary>Читает товары из открытых источников.</summary>
        void LoadProducts();

        /// <summary>После запуска очищает загруженные товары и открытые книги (выбранные пути остаются).</summary>
        void ClearAfterComplete();

        Task AddSourcePathAsync();

        Task AddTargetPathAsync();
    }
}
