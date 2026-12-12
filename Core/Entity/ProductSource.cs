namespace Core.Entity
{
    /// <summary>Строка источника, из которой прочитан товар.</summary>
    public record ProductSource(string FilePath, string FileName, string SheetName, int Row);
}
