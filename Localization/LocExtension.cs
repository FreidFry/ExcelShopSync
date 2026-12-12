using System.ComponentModel;
using Avalonia;
using Avalonia.Markup.Xaml;

namespace Localization;

public class LocExtension(string key) : MarkupExtension
{
    private string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (
            serviceProvider.GetService(typeof(IProvideValueTarget))
            is not IProvideValueTarget
            {
                TargetObject: AvaloniaObject ao,
                TargetProperty: AvaloniaProperty ap
            }
        )
            // Вне свойства Avalonia (например, в сеттере стиля) подписаться не на что — отдаём строку один раз.
            return Loc.Instance[Key];

        Subscribe(new WeakReference<AvaloniaObject>(ao), ap, Key);
        return Loc.Instance[Key];
    }

    // Слабая ссылка: Loc живёт всё время работы программы и держал бы в памяти каждое закрытое окно.
    private static void Subscribe(WeakReference<AvaloniaObject> target, AvaloniaProperty property, string key)
    {
        Loc.Instance.PropertyChanged += Update;

        void Update(object? sender, PropertyChangedEventArgs e)
        {
            if (target.TryGetTarget(out var control))
                control.SetValue(property, Loc.Instance[key]);
            else
                Loc.Instance.PropertyChanged -= Update;
        }
    }
}
