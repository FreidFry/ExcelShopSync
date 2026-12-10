namespace Ui.Extensions;

public static class CollectionExtensions
{
    /// <summary>
    /// Добавляет элементы по одному: у <see cref="System.Collections.ObjectModel.ObservableCollection{T}"/>
    /// нет своего AddRange. null пропускается — у магазина без шаблона заголовков просто нет.
    /// </summary>
    public static void AddRange<T, TItem>(this ICollection<T> collection, IEnumerable<TItem>? items)
        where TItem : T
    {
        if (items is null)
            return;
        foreach (var item in items)
            collection.Add(item);
    }

    /// <summary>Удаляет перечисленные элементы. Список копируется заранее: он может быть той же коллекцией.</summary>
    public static void RemoveRange<T, TItem>(this ICollection<T> collection, IEnumerable<TItem> items)
        where TItem : T
    {
        foreach (var item in items.ToList())
            collection.Remove(item);
    }
}
