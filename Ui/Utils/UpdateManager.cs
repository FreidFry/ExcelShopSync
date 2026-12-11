using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.ViewModels;
using Setup;
using Ui.Interfaces;
using Ui.Windows;

namespace Ui.Utils;

public class UpdateManager(
    ILocalizationService localizationService,
    IConfigurationManager configurationManager,
    ILogger logger,
    IDialogService dialogService,
    IWindowPresenter windowPresenter
)
{
    private const string LatestReleaseUrl =
        "https://api.github.com/repos/FreidFry/ExcelShopSync/releases/latest";

    /// <summary>Страница последнего релиза: туда отправляем, если обновиться само не может.</summary>
    public const string DownloadPageUrl = "https://github.com/FreidFry/ExcelShopSync/releases/latest";
    private const string ChecksumsAssetName = "SHA256SUMS.txt";
    private const string SignatureAssetName = ChecksumsAssetName + ".sig";

    private string? GitVersion;

    /// <summary>Ссылки на файлы последнего релиза: имя → адрес загрузки.</summary>
    private readonly Dictionary<string, string> _assets = [];

    private enum DownloadResult
    {
        Success,
        NoAssetForPlatform,
        Failed,
        Cancelled,
    }

    // Папка exe, а не рабочая папка процесса (её меняет ярлык или запуск из консоли) и не
    // AppContext.BaseDirectory: у релиза (один файл с распаковкой) это временная папка, обновлятора там нет.
    // Без завершающего разделителя: иначе "C:\App\" в аргументах экранирует кавычку.
    private static string AppDirectory =>
        (Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar
        );

    private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    private static string ExeExtension => IsWindows ? ".exe" : "";

    private static string UpdaterName => typeof(Updater).Assembly.GetName().Name!;

    private static string TempUpdaterPath =>
        Path.Combine(AppDirectory, UpdaterName + UpdateInstaller.TempUpdaterSuffix + ExeExtension);

    public async Task<bool> CheckUpdateAsync(bool withErrorsMessage)
    {
        try
        {
            using var client = CreateClient(TimeSpan.FromSeconds(10));
            var json = await client.GetStringAsync(LatestReleaseUrl);
            using var doc = JsonDocument.Parse(json);
            GitVersion = doc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V');

            _assets.Clear();
            foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString();
                var url = asset.GetProperty("browser_download_url").GetString();
                if (name != null && url != null)
                    _assets[name] = url;
            }
#if  DEBUG
            return true;
#endif
            return !string.IsNullOrEmpty(GitVersion);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(e.Message);
            if (withErrorsMessage)
                await ShowErrorAsync("NetworkErrorTitle", "NetworkErrorText");
            return false;
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            if (withErrorsMessage)
                await ShowErrorAsync("UnknownErrorTitle", "UnknownErrorText", e.Message);
            return false;
        }
    }

    public bool CheckVersion()
    {
        try
        {
            var currentVersion = Version.Parse(
                Assembly
                    .GetEntryAssembly()!
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
                    .InformationalVersion.Split("+")[0]
            );
            if (!Version.TryParse(GitVersion, out var latestVersion))
                throw new Exception("Failed to parse version from GitHub.");
#if DEBUG
            return true;
#endif
            return currentVersion < latestVersion;
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            return false;
        }
    }

    /// <summary>
    /// Автопроверка при запуске: не чаще раза в день и только если она включена в настройках.
    /// Ошибки сети молча пропускаются — пользователь сейчас не просил обновляться.
    /// </summary>
    public async Task CheckOnStartupAsync()
    {
#if DEBUG
        // В отладке CheckVersion всегда «находит» обновление, а установка перезаписала бы bin.
        return;
#endif
        var settings = configurationManager.Current;
        if (!settings.AutoCheckUpdate || settings.LastUpdateCheck >= DateTime.Now.Date)
            return;

        if (!await CheckUpdateAsync(false))
            return;

        var draft = configurationManager.Load();
        draft.LastUpdateCheck = DateTime.Now.Date;
        configurationManager.SaveSettings(draft);

        if (!CheckVersion())
            return;

        var title = localizationService.GetMessageString("UpdatesAvailableTitle");
        var msg = localizationService.GetMessageString("UpdatesAvailableText");
        if (await dialogService.QuestionDialogAsync(title, msg))
            await UpdateAppAsync();
    }

    /// <summary>
    /// Уборка после прошлого обновления: временная копия обновлятора и сообщение,
    /// если установка не удалась и обновлятор вернул прежнюю версию.
    /// </summary>
    public async Task ReportPreviousUpdateAsync()
    {
        try
        {
            if (File.Exists(TempUpdaterPath))
                File.Delete(TempUpdaterPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Обновлятор ещё не успел завершиться: удалим при следующем запуске.
        }

        var errorLog = Path.Combine(AppDirectory, UpdateInstaller.ErrorLogFileName);
        if (!File.Exists(errorLog))
            return;

        try
        {
            // Переименовываем, чтобы сообщение показалось один раз, а подробности остались.
            File.Move(errorLog, Path.ChangeExtension(errorLog, ".old.log"), overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e.Message);
            return;
        }
        await ShowManualDownloadAsync("UpdateFailedTitle", "UpdateFailedText");
    }

    // Архив большой, загрузка идёт минутами: показываем ход и даём отменить.
    private async Task<(DownloadResult result, string? filePath)> DownloadWithProgressAsync()
    {
        using var cancellation = new CancellationTokenSource();
        var window = new UpdateProgressWindow();
        EventHandler cancel = (_, _) => cancellation.Cancel();
        window.Closed += cancel;
        var shown = windowPresenter.ShowDialogAsync(window);
        try
        {
            return await DownloadAsync(new Progress<double>(window.ShowProgress), cancellation.Token);
        }
        finally
        {
            window.Closed -= cancel;
            window.Close();
            await shown;
        }
    }

    private async Task<(DownloadResult result, string? filePath)> DownloadAsync(
        IProgress<double> progress,
        CancellationToken cancellationToken
    )
    {
        var assetName = IsWindows
            ? $"ExShSy-{GitVersion}-win-x64.zip"
            : $"ExShSy-{GitVersion}-linux-x64.tar.gz";
        if (!_assets.TryGetValue(assetName, out var downloadUrl))
            return (DownloadResult.NoAssetForPlatform, null);

        // Случайное имя: заранее подложить файл по известному пути нельзя.
        var savePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-{assetName}");
        try
        {
            using var client = CreateClient(TimeSpan.FromMinutes(10));

            // Сначала подпись и суммы: если релиз не подписан, большой архив не качаем.
            var expected = await GetVerifiedChecksumAsync(client, assetName, cancellationToken);
            if (expected == null)
                return (DownloadResult.Failed, null);

            using (var response = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength;
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var file = File.Create(savePath);
                var buffer = new byte[81920];
                long done = 0;
                var shown = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    done += read;
                    // Окну достаточно целых процентов, а не каждого прочитанного куска.
                    var percent = total > 0 ? (int)(done * 100 / total.Value) : 0;
                    if (percent == shown)
                        continue;
                    shown = percent;
                    progress.Report(percent / 100d);
                }
            }

            if (!await UpdateVerifier.FileMatchesChecksumAsync(savePath, expected))
            {
                logger.LogError($"Checksum mismatch for {assetName}; update refused.");
                File.Delete(savePath);
                return (DownloadResult.Failed, null);
            }
            return (DownloadResult.Success, savePath);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInfo("Update download cancelled by user.");
            if (File.Exists(savePath))
                File.Delete(savePath);
            return (DownloadResult.Cancelled, null);
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            if (File.Exists(savePath))
                File.Delete(savePath);
            return (DownloadResult.Failed, null);
        }
    }

    /// <summary>
    /// Сумма архива из подписанного файла сумм. <c>null</c>, если подписи нет, она не сходится
    /// или в сборке нет открытого ключа: без проверенной подписи обновление не ставится.
    /// </summary>
    private async Task<string?> GetVerifiedChecksumAsync(
        HttpClient client,
        string assetName,
        CancellationToken cancellationToken
    )
    {
        var publicKey = UpdateVerifier.LoadEmbeddedPublicKey();
        if (publicKey == null)
        {
            logger.LogError("Build has no update signing public key; update refused.");
            return null;
        }
        if (!_assets.TryGetValue(ChecksumsAssetName, out var checksumsUrl)
            || !_assets.TryGetValue(SignatureAssetName, out var signatureUrl))
        {
            logger.LogError($"Release has no {ChecksumsAssetName} or {SignatureAssetName}; update refused.");
            return null;
        }

        var checksums = await client.GetByteArrayAsync(checksumsUrl, cancellationToken);
        var signature = await client.GetByteArrayAsync(signatureUrl, cancellationToken);
        if (!UpdateVerifier.VerifySignature(checksums, signature, publicKey))
        {
            logger.LogError($"{SignatureAssetName} does not match; update refused.");
            return null;
        }

        var expected = UpdateVerifier.FindChecksum(System.Text.Encoding.UTF8.GetString(checksums), assetName);
        if (expected == null)
            logger.LogError($"{ChecksumsAssetName} has no entry for {assetName}; update refused.");
        return expected;
    }

    public async Task UpdateAppAsync()
    {
        try
        {
            // Проверяем до загрузки: программа в папке без прав на запись (например,
            // Program Files) иначе закрылась бы, а обновлятор ничего не смог бы поменять.
            if (!CanWriteToAppDirectory())
            {
                await ShowManualDownloadAsync("UpdateNoWriteAccessTitle", "UpdateNoWriteAccessText", AppDirectory);
                return;
            }

            var (result, updateArchive) = await DownloadWithProgressAsync();
            switch (result)
            {
                case DownloadResult.NoAssetForPlatform:
                    await ShowManualDownloadAsync("UnsupportedOSUpdateTitle", "UnsupportedOSUpdateText");
                    return;
                case DownloadResult.Cancelled:
                    return;
                case DownloadResult.Failed:
                    await ShowManualDownloadAsync("UpdateDownloadFailedTitle", "UpdateDownloadFailedText");
                    return;
            }

            // Берём сохранённые настройки пользователя, а не значения по умолчанию,
            // иначе обновление перезапишет settings.json.
            var settings = configurationManager.Load();
            settings.LastUpdateCheck = DateTime.Now.Date;
            configurationManager.SaveSettings(settings);

            // Обновлятор запускается из копии: сам Updater тоже есть в архиве и будет заменён.
            var updaterPath = Path.Combine(AppDirectory, UpdaterName + ExeExtension);
            File.Copy(updaterPath, TempUpdaterPath, true);

            var appFileName = Assembly.GetEntryAssembly()!.GetName().Name + ExeExtension;

            var psi = new ProcessStartInfo
            {
                FileName = TempUpdaterPath,
                // Последний аргумент: id процесса, обновлятор дождётся его завершения.
                Arguments = $"\"{updateArchive}\" \"{AppDirectory}\" \"{appFileName}\" {Environment.ProcessId}",
                UseShellExecute = false,
            };

            // Environment.Exit окна не закрывает, а выбор задач и файлов сохраняется именно при закрытии.
            if (
                Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
                {
                    MainWindow.DataContext: IMainViewModel main
                }
            )
                main.SaveSession();

            Process.Start(psi);
            Environment.Exit(0);
        }
        catch (HttpRequestException e)
        {
            logger.LogError(e.Message);
            await ShowManualDownloadAsync("NetworkErrorTitle", "NetworkErrorText");
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            await ShowManualDownloadAsync("UnknownErrorTitle", "UnknownErrorText", e.Message);
        }
    }

    private static bool CanWriteToAppDirectory()
    {
        var probe = Path.Combine(AppDirectory, $".write-test-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("request");
        return client;
    }

    /// <summary>
    /// Ошибка установки обновления: сообщение и предложение открыть страницу загрузки,
    /// чтобы пользователь мог поставить новую версию вручную. Ссылка видна в тексте,
    /// чтобы её можно было скопировать, если браузер не откроется.
    /// </summary>
    private async Task ShowManualDownloadAsync(string titleKey, string msgKey, string? extra = null)
    {
        var title = localizationService.GetErrorString(titleKey);
        var msg = localizationService.GetErrorString(msgKey);
        if (extra != null)
            msg += $"\n\n{extra}";
        msg += $"\n\n{localizationService.GetErrorString("UpdateManualDownloadPrompt")}\n{DownloadPageUrl}";

        if (!await dialogService.QuestionDialogAsync(title, msg, MyIcon.Error))
            return;

        try
        {
            Process.Start(new ProcessStartInfo { FileName = DownloadPageUrl, UseShellExecute = true });
        }
        catch (Exception e)
        {
            // Браузер не открылся: ссылка уже показана в тексте сообщения.
            logger.LogError(e.Message);
        }
    }

    private async Task ShowErrorAsync(string titleKey, string msgKey, string? extra = null)
    {
        var title = localizationService.GetErrorString(titleKey);
        var msg = localizationService.GetErrorString(msgKey);
        if (extra != null)
            msg += $"\n\n{extra}";

        await dialogService.ShowDefaultDialogAsync(title, msg, MyIcon.Error);
    }
}
