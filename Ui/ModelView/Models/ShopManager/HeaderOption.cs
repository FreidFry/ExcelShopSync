namespace Ui.ModelView.Models.ShopManager;

/// <summary>Вариант в списке колонок: <c>Value == null</c> — «не используется».</summary>
public record HeaderOption(string? Value, string Title)
{
    public bool IsNone => Value is null;
}
