using Avalonia.Controls;
using Avalonia.Interactivity;
using Localization;

namespace Ui.Windows;

/// <summary>Ход загрузки обновления. Закрытие окна, в том числе крестиком, отменяет загрузку.</summary>
public partial class UpdateProgressWindow : Window
{
    public UpdateProgressWindow()
    {
        InitializeComponent();
    }

    /// <param name="fraction">Доля загруженного, от 0 до 1.</param>
    public void ShowProgress(double fraction)
    {
        DownloadProgress.IsIndeterminate = false;
        DownloadProgress.Value = fraction * 100;
        StatusText.Text = $"{Loc.Instance["MessagesBox.UpdateProgressText"]} {fraction:P0}";
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
