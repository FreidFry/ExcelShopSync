namespace Ui.ModelView.Models.ProductLinks;

/// <summary>
/// Строка таблицы связей. Ячейки — списком, а не по имени магазина: в имени могут быть
/// символы, которые ломают путь привязки.
/// </summary>
public class LinkRow
{
    private readonly Action<LinkRow, LinkCell, string?> _edited;

    /// <param name="edited">Правка ячейки пользователем: строка, ячейка, прежнее значение.</param>
    public LinkRow(
        int id,
        string? master,
        IEnumerable<(string Shop, string? Article)> articles,
        Action<LinkRow, LinkCell, string?> edited
    )
    {
        Id = id;
        _edited = edited;
        Cells =
        [
            new LinkCell(this, null, master),
            .. articles.Select(a => new LinkCell(this, a.Shop, a.Article)),
        ];
    }

    /// <summary>0 — строка ещё не записана в базу: у неё нет основного артикула.</summary>
    public int Id { get; set; }

    public bool IsNew => Id == 0;

    /// <summary>Основной артикул, затем магазины — в порядке колонок таблицы. Именно List: привязке нужен индексатор.</summary>
    public List<LinkCell> Cells { get; }

    public LinkCell Master => Cells[0];

    internal void OnEdited(LinkCell cell, string? previous) => _edited(this, cell, previous);
}
