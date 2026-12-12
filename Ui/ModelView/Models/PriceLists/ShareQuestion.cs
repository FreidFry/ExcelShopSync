using Core.Entity;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Щёлкнули по колонке, которая уже у другого артикула: сделать её общей или поменяться?</summary>
    /// <param name="Target">Кому отмечали.</param>
    /// <param name="CanSwap">Своя колонка есть: отдать её взамен.</param>
    /// <param name="CanShareAll">В строке больше двух артикулов: колонку можно дать сразу всем.</param>
    public record ShareQuestion(string Text, ColumnPair Target, MarkTool Tool, int Column, bool CanSwap, bool CanShareAll);
}
