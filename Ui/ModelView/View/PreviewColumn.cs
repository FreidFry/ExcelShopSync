namespace Ui.ModelView.View
{
    /// <summary>Колонка таблицы с данными: буква, как в Excel; <c>Label</c> — чем её считает программа.</summary>
    public record PreviewColumn(string Letter, string? Label);
}
