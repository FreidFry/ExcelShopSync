using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;
using Ui.Events;

namespace Ui.UserControls;

public partial class FileContainerControl : UserControl
{
    public FileContainerControl()
    {
        InitializeComponent();
        UpdateEditButtonLayout();
    }

    public static readonly StyledProperty<string> StatusKeyProperty =
        AvaloniaProperty.Register<FileContainerControl, string>(nameof(StatusKey));

    public static readonly StyledProperty<object?> CartTitleProperty =
        AvaloniaProperty.Register<FileContainerControl, object?>(nameof(CartTitle));

    public static readonly StyledProperty<object?> GetFileContentProperty =
        AvaloniaProperty.Register<FileContainerControl, object?>(nameof(GetFileContent));

    public static readonly StyledProperty<object?> GetFileToolTipProperty =
        AvaloniaProperty.Register<FileContainerControl, object?>(nameof(GetFileToolTip));

    public static readonly StyledProperty<ICommand?> GetFileCommandProperty =
        AvaloniaProperty.Register<FileContainerControl, ICommand?>(nameof(GetFileCommand));

    public static readonly StyledProperty<bool> HasEditButtonProperty =
        AvaloniaProperty.Register<FileContainerControl, bool>(nameof(HasEditButton));

    public static readonly StyledProperty<object?> EditContentProperty =
        AvaloniaProperty.Register<FileContainerControl, object?>(nameof(EditContent));

    public static readonly StyledProperty<object?> EditToolTipProperty =
        AvaloniaProperty.Register<FileContainerControl, object?>(nameof(EditToolTip));

    public static readonly StyledProperty<ICommand?> EditCommandProperty =
        AvaloniaProperty.Register<FileContainerControl, ICommand?>(nameof(EditCommand));

    public string StatusKey
    {
        get => GetValue(StatusKeyProperty);
        set => SetValue(StatusKeyProperty, value);
    }

    public object? CartTitle
    {
        get => GetValue(CartTitleProperty);
        set => SetValue(CartTitleProperty, value);
    }

    public object? GetFileContent
    {
        get => GetValue(GetFileContentProperty);
        set => SetValue(GetFileContentProperty, value);
    }

    public object? GetFileToolTip
    {
        get => GetValue(GetFileToolTipProperty);
        set => SetValue(GetFileToolTipProperty, value);
    }

    public ICommand? GetFileCommand
    {
        get => GetValue(GetFileCommandProperty);
        set => SetValue(GetFileCommandProperty, value);
    }

    public bool HasEditButton
    {
        get => GetValue(HasEditButtonProperty);
        set => SetValue(HasEditButtonProperty, value);
    }

    public object? EditContent
    {
        get => GetValue(EditContentProperty);
        set => SetValue(EditContentProperty, value);
    }

    public object? EditToolTip
    {
        get => GetValue(EditToolTipProperty);
        set => SetValue(EditToolTipProperty, value);
    }

    public ICommand? EditCommand
    {
        get => GetValue(EditCommandProperty);
        set => SetValue(EditCommandProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (!string.IsNullOrEmpty(StatusKey))
            UpdateTextBlockEvents.RegistrationTextBlockEvent(StatusKey, FileStatusText);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HasEditButtonProperty)
            UpdateEditButtonLayout();
    }

    private void UpdateEditButtonLayout()
    {
        var hasEdit = HasEditButton;
        EditFileButton.IsVisible = hasEdit;
        Grid.SetColumnSpan(GetFileButton, hasEdit ? 1 : 2);
    }
}
