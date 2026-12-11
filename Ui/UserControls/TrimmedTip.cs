using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ui.UserControls
{
    /// <summary>Показывает полный текст во всплывающей подсказке, но только если он не поместился.</summary>
    public class TrimmedTip : AvaloniaObject
    {
        public static readonly AttachedProperty<bool> IsEnabledProperty =
            AvaloniaProperty.RegisterAttached<TrimmedTip, TextBlock, bool>("IsEnabled");

        static TrimmedTip()
        {
            IsEnabledProperty.Changed.AddClassHandler<TextBlock>(
                (text, e) =>
                {
                    if (!e.GetNewValue<bool>())
                        return;
                    // Без фона подсказка появлялась бы только над самими буквами.
                    text.Background ??= Brushes.Transparent;
                    text.Bind(ToolTip.TipProperty, text.GetObservable(TextBlock.TextProperty));
                    ToolTip.AddToolTipOpeningHandler(text, (_, args) => args.Cancel = !IsTrimmed(text));
                }
            );
        }

        public static bool GetIsEnabled(TextBlock text) => text.GetValue(IsEnabledProperty);

        public static void SetIsEnabled(TextBlock text, bool value) => text.SetValue(IsEnabledProperty, value);

        public static bool IsTrimmed(TextBlock text) => text.TextLayout.TextLines.Any(line => line.HasCollapsed);
    }
}
