using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using GeneratorAttributes;
using Ui.Events;

namespace Ui.UserControls;

public partial class FileContainerControl : UserControl
{
    public FileContainerControl()
    {
        InitializeComponent();
        UpdateEditButtonLayout();
    }

    [GenerateStyledProperty]
    private string statusKey,
        cartTitle,
        getFileContent,
        editContent;

    [GenerateStyledProperty]
    private object? getFileToolTip,
        editToolTip;

    [GenerateStyledProperty]
    private ICommand? getFileCommand,
        editCommand;

    [GenerateStyledProperty]
    private bool hasEditButton;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (!string.IsNullOrEmpty(statusKey))
            UpdateTextBlockEvents.RegistrationTextBlockEvent(statusKey, FileStatusText);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HasEditButtonProperty)
            UpdateEditButtonLayout();
    }

    private void UpdateEditButtonLayout()
    {
        var hasEdit = hasEditButton;
        EditFileButton.IsVisible = hasEdit;
        Grid.SetColumnSpan(GetFileButton, hasEdit ? 1 : 2);
    }
}
