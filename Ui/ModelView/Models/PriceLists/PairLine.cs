using Core.Entity;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Артикул в описании блока и его колонки; щелчок выбирает, кому пойдёт следующая колонка.</summary>
    /// <param name="Article">Буква колонки артикула.</param>
    /// <param name="IsSwapping">Нажали «поменяться»: ждём, с кем.</param>
    public record PairLine(
        ColumnPair Pair,
        string Article,
        IReadOnlyList<ValueBadge> Values,
        bool IsSelected,
        bool CanSwap,
        bool IsSwapping
    )
    {
        public bool HasProblem => Values.Count == 0;
    }
}
