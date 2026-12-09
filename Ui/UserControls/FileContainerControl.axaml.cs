using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using GeneratorAttributes;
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

    [GenerateStyledProperty]
    private string statusKey,
        cartTitle,
        getFileContent,
        editContent;

    [GenerateStyledProperty]
    private string? cardHint;

    [GenerateStyledProperty]
    private Geometry? iconData;

    [GenerateStyledProperty]
    private object? getFileToolTip,
        editToolTip;

    [GenerateStyledProperty]
    private ICommand? getFileCommand,
        editCommand;

    [GenerateStyledProperty]
    private bool hasEditButton;

    private bool _registered;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Подписываемся один раз: иначе при каждом повторном подключении к дереву
        // добавлялся бы ещё один обработчик.
        if (!_registered && !string.IsNullOrEmpty(statusKey))
        {
            UpdateTextBlockEvents.RegistrationTextBlockEvent(statusKey, FileStatusText);
            _registered = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HasEditButtonProperty)
            UpdateEditButtonLayout();
    }

    private void UpdateEditButtonLayout() => EditFileButton.IsVisible = hasEditButton;

    private void UpdateFileChip()
    {
        var hasFiles = !string.IsNullOrEmpty(FileStatusText.Text);
        FileStatusText.IsVisible = hasFiles;
        FilePlaceholder.IsVisible = !hasFiles;
        FileChip.Classes.Set("empty", !hasFiles);
        ToolTip.SetTip(FileChip, hasFiles ? FileStatusText.Text : null);
    }
}
