namespace Core.Reports
{
    public enum SkipReason
    {
        /// <summary>Артикул из файла не найден в файлах-источниках.</summary>
        NotFoundInSource,

        /// <summary>В числовой колонке не число (текст, лишние символы).</summary>
        NotANumber,

        /// <summary>В строке есть данные, но артикул пустой: строку не с чем сопоставить.</summary>
        EmptyArticle,
    }
}
