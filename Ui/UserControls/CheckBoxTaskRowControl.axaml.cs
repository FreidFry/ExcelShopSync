using Avalonia.Interactivity;
using GeneratorAttributes;
using Ui.ModelView;

namespace Ui.UserControls;

public partial class CheckBoxTaskRowControl : TaskRowControl
{
    public CheckBoxTaskRowControl()
    {
        InitializeComponent();
        TaskRow.RowButtonClick += OnRowButtonClick;
    }

    [GenerateStyledProperty]
    private string tag;

    [GenerateStyledProperty]
    private bool? isChecked;

    public override void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        var newValue = !(TaskCheckBox.IsChecked ?? false);
        IsChecked = newValue;
        NotifyCommand(newValue);
        e.Handled = true;
    }

    // IsChecked можно задать снаружи (восстановление прошлого выбора), флажок следует за ним.
    protected override void OnPropertyChanged(Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCheckedProperty)
        {
            TaskCheckBox.IsChecked = IsChecked;
            // Класс подсвечивает включённую строку (см. TaskRowStyles).
            TaskRow.Classes.Set("checked", IsChecked == true);
        }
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
