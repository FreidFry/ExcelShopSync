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

        /// <summary>Статус наличия из источника не распознан, поэтому не перенесён.</summary>
        UnknownAvailability,

        /// <summary>Число из источника не перенесено: текст, отрицательное или неоднозначная запись.</summary>
        BadSourceNumber,

        /// <summary>Ячейка скрыта объединением: значение в неё не записать.</summary>
        MergedCell,

        /// <summary>Дату из источника не удалось прочитать: она записана не в формате шаблона магазина.</summary>
        BadSourceDate,

        /// <summary>Артикул повторяется в источниках с другим значением; использовано первое.</summary>
        DuplicateArticle,

        /// <summary>Товар в источнике есть, но нужного значения у него нет.</summary>
        NoValueInSource,
    }
}
