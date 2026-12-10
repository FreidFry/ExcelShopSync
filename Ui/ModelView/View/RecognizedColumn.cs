namespace Ui.ModelView.View
{
    /// <summary>Строка «значение → колонка файла». <c>Header == null</c> — колонка не найдена.</summary>
    public record RecognizedColumn(string Label, string? Header, string? Letter, string? Sample)
    {
        public bool IsFound => Header is not null;
    }
}
