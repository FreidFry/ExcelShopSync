using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Legacy;

/// <summary>Колонка таблицы, как её описывает сама SQLite.</summary>
[Keyless]
public class LegacyColumn
{
    [Column("name")]
    public required string Name { get; set; }
}
