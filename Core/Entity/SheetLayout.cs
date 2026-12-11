namespace Core.Entity
{
    /// <summary>Разметка листа. Блоки идут по возрастанию строк.</summary>
    public class SheetLayout
    {
        public string Sheet { get; set; } = string.Empty;
        public List<LayoutBlock> Blocks { get; set; } = [];
    }
}
