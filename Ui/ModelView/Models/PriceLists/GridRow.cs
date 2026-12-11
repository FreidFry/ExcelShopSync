namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Строка листа в таблице; номер — как в Excel.</summary>
    public record GridRow(int Number, List<string> Cells);
}
