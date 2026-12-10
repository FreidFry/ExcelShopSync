using ReactiveUI;

namespace Ui.ModelView.Models.ProductLinks;

/// <summary>Ячейка таблицы связей.</summary>
/// <param name="shop">Магазин; <c>null</c> — колонка основного артикула.</param>
public class LinkCell(LinkRow row, string? shop, string? value) : ReactiveObject
{
    private string? _value = string.IsNullOrWhiteSpace(value) ? null : value;

    public string? Shop { get; } = shop;
    public bool IsMaster => Shop is null;

    public string? Value
    {
        get => _value;
        set
        {
            // Пробелы по краям при вставке из Excel незаметны, но артикул с ними не найдётся.
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (normalized == _value)
                return;
            var previous = _value;
            SetSilently(normalized);
            row.OnEdited(this, previous);
        }
    }

    /// <summary>Меняет значение без сохранения — для возврата прежнего после неудачной правки.</summary>
    public void SetSilently(string? value)
    {
        _value = value;
        this.RaisePropertyChanged(nameof(Value));
    }
}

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
