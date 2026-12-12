namespace Core.Entity
{
    /// <summary>Цена, записанная в ячейку задачей.</summary>
    /// <param name="Exact">Цена до округления: в ячейке она уже с двумя знаками.</param>
    /// <param name="PreviousValue">Значение ячейки до записи.</param>
    /// <param name="PreviousStyle">Оформление ячейки до записи.</param>
    /// <param name="HadFormula">В ячейке была формула.</param>
    public sealed record WrittenPrice(decimal Exact, object? PreviousValue, int PreviousStyle, bool HadFormula);
}
