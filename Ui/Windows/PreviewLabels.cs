namespace Ui.Windows
{
    /// <summary>Подписи групп на языке интерфейса.</summary>
    /// <param name="CountFormat">Формат числа записей, <c>{0}</c> — число.</param>
    /// <param name="MaxFormat">Формат наибольшего изменения в группе, <c>{0}</c> — процент.</param>
    public sealed record PreviewLabels(string File, string Sheet, string Article, string NoArticle, string CountFormat, string MaxFormat)
    {
        public static PreviewLabels Plain { get; } = new("File", "Sheet", "Article", "(no article)", "{0}", "{0}");
    }
}
