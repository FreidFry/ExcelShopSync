using Avalonia.Interactivity;
using GeneratorAttributes;
using Ui.ModelView;

namespace Ui.UserControls;

/// <summary>
/// Строка задачи с полем ввода (например, процент наценки) и флажком.
/// Клик по строке переключает флажок и сообщает команде, как в <see cref="CheckBoxTaskRowControl"/>;
/// текст поля доступен через <see cref="Value"/> для привязки к модели окна.
/// </summary>
public partial class TextBoxTaskRowControl : TaskRowControl
{
    public TextBoxTaskRowControl()
    {
        InitializeComponent();
        TaskRow.RowButtonClick += OnRowButtonClick;
    }

    [GenerateStyledProperty]
    private string tag;

    [GenerateStyledProperty]
    private string? value;

    public override void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        var newValue = !(TaskCheckBox.IsChecked ?? false);
        TaskCheckBox.IsChecked = newValue;
        NotifyCommand(newValue);
        e.Handled = true;

        // После включения сразу ставим курсор в поле, чтобы ввести процент.
        if (newValue)
            TaskTextBox.Focus();
    }

    private void NotifyCommand(bool? isChecked)
    {
        var propertyName = Tag?.ToString();
        if (string.IsNullOrEmpty(propertyName) || Command is null)
            return;

        if (!Command.CanExecute(null))
            return;

        Command.Execute(new TaskToggleParameter(propertyName, isChecked));
    }
}
