using System.Text.Json.Serialization;

namespace Core.Entity
{
    /// <summary>Колонки одного товара в строке прайс-листа: артикул и то, что к нему относится. Номера с 1.</summary>
    public class ColumnPair
    {
        public int Article { get; set; }
        public int? Price { get; set; }
        public int? Quantity { get; set; }
        public int? Availability { get; set; }

        [JsonIgnore]
        public bool HasValues => Price != null || Quantity != null || Availability != null;
    }
}
