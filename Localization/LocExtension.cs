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

        Loc.Instance.PropertyChanged += (_, _) => Update();
        return Loc.Instance[Key];

        void Update() => ao.SetValue(ap, Loc.Instance[Key]);
    }
}
