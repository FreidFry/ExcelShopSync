namespace Ui.Windows
{
    /// <summary>Строка таблицы предпросмотра: группа или запись. Уровень задаёт отступ.</summary>
    public interface IPreviewNode
    {
        int Level { get; }
    }
}
