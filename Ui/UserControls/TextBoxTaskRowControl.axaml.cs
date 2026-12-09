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

    [GenerateStyledProperty]
    private bool? isChecked;

    [GenerateStyledProperty]
    private bool hasError;

    [GenerateStyledProperty]
    private string? errorText;

    // IsChecked можно задать снаружи (восстановление прошлого выбора), флажок следует за ним.
    protected override void OnPropertyChanged(Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCheckedProperty)
        {
            TaskCheckBox.IsChecked = IsChecked;
            TaskRow.Classes.Set("checked", IsChecked == true);
        }
        else if (
            change.Property == HasErrorProperty
            || change.Property == ErrorTextProperty
            || change.Property == DescriptionProperty
        )
        {
            TaskTextBox.Classes.Set("error", HasError);
            Avalonia.Controls.ToolTip.SetTip(TaskTextBox, HasError ? ErrorText : null);
            // Причина ошибки — на месте пояснения строки, чтобы её было видно без наведения.
            TaskRow.Classes.Set("hasError", HasError);
            TaskRow.Description = HasError && !string.IsNullOrEmpty(ErrorText) ? ErrorText : Description;
        }
    }

    public override void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        var newValue = !(TaskCheckBox.IsChecked ?? false);
        IsChecked = newValue;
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
