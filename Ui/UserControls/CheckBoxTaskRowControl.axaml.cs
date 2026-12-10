using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ui.ModelView;

namespace Ui.UserControls;

/// <summary>
/// Строка задачи с флажком. Может иметь подпункты (<see cref="SubContent"/>): они лежат
/// в раскрывающейся панели под строкой, а не отдельными задачами. Включение задачи
/// раскрывает её подпункты; какие панели закрыть при этом, решает <see cref="TaskAccordion"/>
/// по событию <see cref="ActivatedEvent"/>.
/// </summary>
public partial class CheckBoxTaskRowControl : TaskRowControl
{
    /// <summary>Пользователь щёлкнул по строке или по стрелке подпунктов.</summary>
    public static readonly RoutedEvent<RoutedEventArgs> ActivatedEvent = RoutedEvent.Register<
        CheckBoxTaskRowControl,
        RoutedEventArgs
    >("Activated", RoutingStrategies.Bubble);

    public CheckBoxTaskRowControl()
    {
        InitializeComponent();
        TaskRow.RowButtonClick += OnRowButtonClick;
    }

    // Состояние можно получать двумя путями: привязкой IsChecked (список задач) или командой,
    // которой передаётся имя из встроенного Control.Tag (окно настроек).

    public static readonly StyledProperty<bool?> IsCheckedProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        bool?
    >(nameof(IsChecked));

    public bool? IsChecked
    {
        get => GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public static readonly StyledProperty<bool> IsPartialProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        bool
    >(nameof(IsPartial));

    /// <summary>Задача включена, но не все её подпункты.</summary>
    public bool IsPartial
    {
        get => GetValue(IsPartialProperty);
        set => SetValue(IsPartialProperty, value);
    }

    public static readonly StyledProperty<object?> SubContentProperty= AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        object?
    >(nameof(SubContent));

    /// <summary>Подпункты задачи; null — подпунктов нет.</summary>
    public object? SubContent
    {
        get => GetValue(SubContentProperty);
        set => SetValue(SubContentProperty, value);
    }

    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        bool
    >(nameof(IsExpanded));

    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public static readonly StyledProperty<string?> SummaryProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        string?
    >(nameof(Summary));

    /// <summary>Краткая сводка включённых подпунктов («+10% · округление»); пусто — ничего не включено.</summary>
    public string? Summary
    {
        get => GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    public static readonly StyledProperty<bool> HasErrorProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        bool
    >(nameof(HasError));

    public bool HasError
    {
        get => GetValue(HasErrorProperty);
        set => SetValue(HasErrorProperty, value);
    }

    public static readonly StyledProperty<string?> ErrorTextProperty = AvaloniaProperty.Register<
        CheckBoxTaskRowControl,
        string?
    >(nameof(ErrorText));

    public string? ErrorText
    {
        get => GetValue(ErrorTextProperty);
        set => SetValue(ErrorTextProperty, value);
    }

    public bool HasSubOptions => SubContent != null;

    public override void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        // Берём состояние задачи, а не флажка: у флажка null означает «включена частично».
        var newValue = IsChecked != true;
        IsChecked = newValue;
        NotifyCommand(newValue);
        e.Handled = true;

        // Включили — сразу показываем подпункты; выключили — они больше не нужны.
        if (HasSubOptions)
        {
            IsExpanded = newValue;
            if (newValue)
                FocusFirstInput();
        }
        RaiseEvent(new RoutedEventArgs(ActivatedEvent, this));
    }

    private void OnExpandClick(object? sender, RoutedEventArgs e)
    {
        // Не даём щелчку дойти до кнопки строки: иначе он переключит задачу.
        e.Handled = true;
        IsExpanded = !IsExpanded;
        RaiseEvent(new RoutedEventArgs(ActivatedEvent, this));
    }

    // Поле ввода (процент наценки) становится видимым только после раскрытия панели.
    private void FocusFirstInput() =>
        Dispatcher.UIThread.Post(
            () => SubPanel.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus(),
            DispatcherPriority.Loaded
        );

    // IsChecked можно задать снаружи (восстановление прошлого выбора), флажок следует за ним.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCheckedProperty)
        {
            // Класс подсвечивает включённую строку (см. TaskRowStyles).
            TaskRow.Classes.Set("checked", IsChecked == true);
            // Выключенную задачу сворачиваем; раскрыть её подпункты можно и стрелкой.
            if (IsChecked != true)
                IsExpanded = false;
            UpdateOptionsState();
        }
        else if (change.Property == IsExpandedProperty)
        {
            var expanded = IsExpanded && HasSubOptions;
            SubPanel.IsVisible = expanded;
            Group.Classes.Set("expanded", expanded);
            ExpandButton.Classes.Set("expanded", expanded);
        }
        else if (
            change.Property == SubContentProperty
            || change.Property == SummaryProperty
            || change.Property == IsPartialProperty
        )
        {
            UpdateOptionsState();
        }
        else if (
            change.Property == HasErrorProperty
            || change.Property == ErrorTextProperty
            || change.Property == DescriptionProperty
        )
        {
            // Причина ошибки — на месте пояснения строки, чтобы её было видно и при свёрнутой панели.
            TaskRow.Classes.Set("hasError", HasError);
            TaskRow.Description = HasError && !string.IsNullOrEmpty(ErrorText) ? ErrorText : Description;
        }
    }

    // Вид флажка зависит от подпунктов: включены все — галочка, не все — полоска.
    // Стрелка видна всегда, чтобы сразу было понятно, что у задачи есть подпункты.
    private void UpdateOptionsState()
    {
        var on = IsChecked == true;
        TaskCheckBox.IsChecked = on && IsPartial ? null : on;

        var hasSummary = on && !string.IsNullOrEmpty(Summary);
        ExpandButton.IsVisible = HasSubOptions;
        SummaryPill.IsVisible = hasSummary;
        SummaryText.Text = Summary;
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
