using System.Net;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Core.Enums;
using Core.Interfaces.Common;

namespace Ui.Windows;

public partial class CheckConnectionWindow : Window
{
    private const string ClassName = "CheckConnectionWindow";

    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private readonly ILocalizationService _localizationService;
    private readonly ILogger _logger;
    private readonly IDialogService _dialogService;

#if DESIGNER
    public CheckConnectionWindow()
    {
        InitializeComponent();
    }
#endif

    public CheckConnectionWindow(
        ILocalizationService localizationService,
        ILogger logger,
        IDialogService dialogService
    )
    {
        InitializeComponent();

        _localizationService = localizationService;
        _logger = logger;
        _dialogService = dialogService;
    }

    public async Task<bool> CheckGitHubConnection(
        TextBlock? text = null,
        ProgressBar? progress = null
    )
    {
        if (text != null)
            text.Text = _localizationService.GetString(ClassName, "CheckConnection");
        if (progress != null)
            progress.IsIndeterminate = true;
        try
        {
            // Обновления берутся с GitHub; разрешения имени достаточно, чтобы понять, есть ли сеть, без запроса к API.
            await Dns.GetHostEntryAsync("github.com", _cancellationTokenSource.Token);

            if (text != null)
                text.Text = _localizationService.GetString(ClassName, "Connected");
            return true;
        }
        catch (OperationCanceledException e)
        {
            _logger.LogInfo(e.Message);
            return false;
        }
        catch (Exception e)
        {
            if (text != null)
                text.Text = _localizationService.GetString(ClassName, "ConnectionError");
            if (progress != null)
            {
                progress.IsIndeterminate = false;
                progress.Value = 1;
            }
            var title = _localizationService.GetErrorString("NetworkErrorTitle");
            var msg = _localizationService.GetErrorString("NetworkErrorText");
            await _dialogService.ShowStandardDialogAsWindowAsync(
                title,
                msg,
                MyButtonEnum.Ok,
                MyIcon.Error
            );
            _logger.LogError(e.Message);
            return false;
        }
        finally
        {
            Close();
        }
    }

    private void CancelButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _cancellationTokenSource.Cancel();
        CancelToken?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? CancelToken;
}
