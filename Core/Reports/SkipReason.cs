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

        /// <summary>Дату из источника не удалось прочитать: она записана не в формате шаблона магазина.</summary>
        BadSourceDate,

        /// <summary>Артикул повторяется в источниках с другим значением; это значение не использовано.</summary>
        DuplicateArticle,

        /// <summary>Товар в источнике есть, но нужного значения у него нет.</summary>
        NoValueInSource,

        /// <summary>Скидка в источнике уже закончилась: ни она, ни её даты не перенесены.</summary>
        ExpiredDiscount,

        // Дальше — предупреждения: значение записано или прочитано, но на него стоит посмотреть.

        /// <summary>После запуска цена стала нулевой.</summary>
        ZeroPrice,

        /// <summary>Скидка больше 100%.</summary>
        DiscountOver100,

        /// <summary>Старая цена ниже новой: скидка выглядела бы подорожанием.</summary>
        OldPriceBelowPrice,

        /// <summary>Скидка начинается позже, чем заканчивается.</summary>
        DiscountDatesSwapped,

        /// <summary>Артикул не найден, но в источниках есть очень похожий.</summary>
        SimilarArticle,

        /// <summary>У артикула нет связи, но в базе связей этого магазина есть очень похожий.</summary>
        SimilarLink,

        /// <summary>Excel показывает артикул с нулями впереди, а в ячейке их нет.</summary>
        LeadingZeros,

        /// <summary>Слово из источника значит в шаблоне магазина сразу несколько статусов.</summary>
        AmbiguousStatus,

        /// <summary>Скидка перенесена, но дата её окончания в обновляемом файле уже прошла.</summary>
        TargetDiscountEnded,

        /// <summary>В изменённом файле есть формулы: их результат прежний, пока файл не пересохранят в Excel.</summary>
        FormulaNotRecalculated,
    }
}
