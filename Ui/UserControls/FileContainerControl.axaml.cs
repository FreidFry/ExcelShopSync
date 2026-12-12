using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Ui.Events;

namespace Ui.UserControls;

public partial class FileContainerControl : UserControl
{
    public FileContainerControl()
    {
        InitializeComponent();
        UpdateEditButtonLayout();

        // Подпись с файлами обновляется событием UpdateTextBlockEvents; по её тексту
        // переключаем плашку между «файлы не выбраны» и списком файлов.
        FileStatusText.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
                UpdateFileChip();
        };
    }

    public static readonly StyledProperty<string?> StatusKeyProperty = AvaloniaProperty.Register<
        FileContainerControl,
        string?
    >(nameof(StatusKey));

    public string? StatusKey
    {
        get => GetValue(StatusKeyProperty);
        set => SetValue(StatusKeyProperty, value);
    }

    public static readonly StyledProperty<string?> CartTitleProperty = AvaloniaProperty.Register<
        FileContainerControl,
        string?
    >(nameof(CartTitle));

    public string? CartTitle
    {
        get => GetValue(CartTitleProperty);
        set => SetValue(CartTitleProperty, value);
    }

    public static readonly StyledProperty<string?> GetFileContentProperty = AvaloniaProperty.Register<
        FileContainerControl,
        string?
    >(nameof(GetFileContent));

    public string? GetFileContent
    {
        get => GetValue(GetFileContentProperty);
        set => SetValue(GetFileContentProperty, value);
    }

    public static readonly StyledProperty<string?> EditContentProperty = AvaloniaProperty.Register<
        FileContainerControl,
        string?
    >(nameof(EditContent));

    public string? EditContent
    {
        get => GetValue(EditContentProperty);
        set => SetValue(EditContentProperty, value);
    }

    public static readonly StyledProperty<string?> CardHintProperty = AvaloniaProperty.Register<
        FileContainerControl,
        string?
    >(nameof(CardHint));

    public string? CardHint
    {
        get => GetValue(CardHintProperty);
        set => SetValue(CardHintProperty, value);
    }

    public static readonly StyledProperty<Geometry?> IconDataProperty = AvaloniaProperty.Register<
        FileContainerControl,
        Geometry?
    >(nameof(IconData));

    public Geometry? IconData
    {
        get => GetValue(IconDataProperty);
        set => SetValue(IconDataProperty, value);
    }

    public static readonly StyledProperty<object?> GetFileToolTipProperty = AvaloniaProperty.Register<
        FileContainerControl,
        object?
    >(nameof(GetFileToolTip));

    public object? GetFileToolTip
    {
        get => GetValue(GetFileToolTipProperty);
        set => SetValue(GetFileToolTipProperty, value);
    }

    public static readonly StyledProperty<object?> EditToolTipProperty = AvaloniaProperty.Register<
        FileContainerControl,
        object?
    >(nameof(EditToolTip));

    public object? EditToolTip
    {
        get => GetValue(EditToolTipProperty);
        set => SetValue(EditToolTipProperty, value);
    }

    public static readonly StyledProperty<ICommand?> GetFileCommandProperty = AvaloniaProperty.Register<
        FileContainerControl,
        ICommand?
    >(nameof(GetFileCommand));

    public ICommand? GetFileCommand
    {
        get => GetValue(GetFileCommandProperty);
        set => SetValue(GetFileCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> EditCommandProperty = AvaloniaProperty.Register<
        FileContainerControl,
        ICommand?
    >(nameof(EditCommand));

    public ICommand? EditCommand
    {
        get => GetValue(EditCommandProperty);
        set => SetValue(EditCommandProperty, value);
    }

    public static readonly StyledProperty<bool> HasEditButtonProperty = AvaloniaProperty.Register<
        FileContainerControl,
        bool
    >(nameof(HasEditButton));

    public bool HasEditButton
    {
        get => GetValue(HasEditButtonProperty);
        set => SetValue(HasEditButtonProperty, value);
    }

    private bool _registered;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Подписываемся один раз: иначе при каждом повторном подключении к дереву
        // добавлялся бы ещё один обработчик.
        if (!_registered && !string.IsNullOrEmpty(StatusKey))
        {
            UpdateTextBlockEvents.RegistrationTextBlockEvent(StatusKey, FileStatusText);
            _registered = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HasEditButtonProperty)
            UpdateEditButtonLayout();
    }

    private void UpdateEditButtonLayout() => EditFileButton.IsVisible = HasEditButton;

    private void UpdateFileChip()
    {
        var hasFiles = !string.IsNullOrEmpty(FileStatusText.Text);
        FileStatusText.IsVisible = hasFiles;
        FilePlaceholder.IsVisible = !hasFiles;
        FileChip.Classes.Set("empty", !hasFiles);
        ToolTip.SetTip(FileChip, hasFiles ? FileStatusText.Text : null);
    }
}
