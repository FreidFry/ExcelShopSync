using Avalonia;

namespace Ui.UserControls;

public partial class ComboBoxTaskRowControl : TaskRowControl
{
    public ComboBoxTaskRowControl()
    {
        InitializeComponent();
    }

    public static readonly StyledProperty<object?> ItemsSourceProperty = AvaloniaProperty.Register<
        ComboBoxTaskRowControl,
        object?
    >(nameof(ItemsSource));

    public object? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public static readonly StyledProperty<object?> SelectedItemProperty = AvaloniaProperty.Register<
        ComboBoxTaskRowControl,
        object?
    >(nameof(SelectedItem));

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }
}
