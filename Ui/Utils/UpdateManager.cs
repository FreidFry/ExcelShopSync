using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Core.Enums;
using Core.Interfaces.Common;

namespace Ui.Utils;

public class UpdateManager(
    ILocalizationService localizationService,
    IConfigurationManager configurationManager,
    ILogger logger,
    IDialogService dialogService
)
{
    private string? GitVersion;

    public async Task<bool> CheckUpdateAsync(bool withErrorsMessage)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("request");
            client.Timeout = TimeSpan.FromSeconds(10);
            var json = await client.GetStringAsync(
                "https://api.github.com/repos/FreidFry/ExcelShopSync/releases/latest"
            );
            using var doc = JsonDocument.Parse(json);
            GitVersion = doc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V');
#if  DEBUG
            return true;
#endif
            return !string.IsNullOrEmpty(GitVersion);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(e.Message);
            if (withErrorsMessage)
            {
                var title = localizationService.GetErrorString("NetworkErrorTitle");
                var msg = localizationService.GetErrorString("NetworkErrorText");
                await dialogService.ShowStandardDialogAsWindowAsync(
                    title,
                    msg,
                    MyButtonEnum.Ok,
                    MyIcon.Error
                );
            }
            return false;
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            if (withErrorsMessage)
            {
                var title = localizationService.GetErrorString("UnknownErrorTitle");
                var msg =
                    localizationService.GetErrorString("UnknownErrorText") + $"\n\n{e.Message}";
                await dialogService.ShowStandardDialogAsWindowAsync(
                    title,
                    msg,
                    MyButtonEnum.Ok,
                    MyIcon.Error
                );
            }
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

    private async Task<(bool isSuccess, string? filePath)> DownloadAsync()
    {
        try
        {
            var assetName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? $"ExShSy-{GitVersion}-win-x64.zip"
                : $"ExShSy-{GitVersion}-linux-x64.tar.gz";
            // Случайное имя: заранее подложить файл по известному пути нельзя.
            var savePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-{assetName}");

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("request");
            client.Timeout = TimeSpan.FromMinutes(10);

            var json = await client.GetStringAsync(
                "https://api.github.com/repos/FreidFry/ExcelShopSync/releases/latest"
            );
            using var doc = JsonDocument.Parse(json);

            string? downloadUrl = null;
            string? checksumsUrl = null;
            foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString();
                if (name == assetName)
                    downloadUrl = asset.GetProperty("browser_download_url").GetString();
                else if (name == ChecksumsAssetName)
                    checksumsUrl = asset.GetProperty("browser_download_url").GetString();
            }

            if (downloadUrl == null)
            {
                var title = localizationService.GetErrorString("UnsupportedOSUpdateTitle");
                var msg = localizationService.GetErrorString("UnsupportedOSUpdateText");
                await dialogService.ShowStandardDialogAsWindowAsync(
                    title,
                    msg,
                    MyButtonEnum.Ok,
                    MyIcon.Error
                );
                return (false, null);
            }

            using var response = await client.GetAsync(
                downloadUrl,
                HttpCompletionOption.ResponseHeadersRead
            );
            response.EnsureSuccessStatusCode();

            await using (var stream = await response.Content.ReadAsStreamAsync())
            await using (var file = File.Create(savePath))
                await stream.CopyToAsync(file);

            if (!await VerifyChecksumAsync(client, checksumsUrl, assetName, savePath))
            {
                File.Delete(savePath);
                return (false, null);
            }
            return (true, savePath);
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            return (false, null);
        }
    }

    private const string ChecksumsAssetName = "SHA256SUMS.txt";

    /// <summary>
    /// Сверяет SHA-256 архива с файлом контрольных сумм из того же релиза.
    /// Защищает от повреждённой или подменённой при загрузке копии; без файла сумм
    /// обновление не ставится.
    /// </summary>
    private async Task<bool> VerifyChecksumAsync(
        HttpClient client,
        string? checksumsUrl,
        string assetName,
        string filePath
    )
    {
        if (checksumsUrl == null)
        {
            logger.LogError($"Release has no {ChecksumsAssetName}; update refused.");
            return false;
        }

        var checksums = await client.GetStringAsync(checksumsUrl);
        var expected = checksums
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2 && parts[1].TrimStart('*') == assetName)
            .Select(parts => parts[0])
            .FirstOrDefault();
        if (expected == null)
        {
            logger.LogError($"{ChecksumsAssetName} has no entry for {assetName}; update refused.");
            return false;
        }

        await using var file = File.OpenRead(filePath);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
        if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            return true;

        logger.LogError($"Checksum mismatch for {assetName}: expected {expected}, got {actual}.");
        return false;
    }

    public async Task UpdateAppAsync()
    {
        try
        {
            var (success, updateArchive) = await DownloadAsync();
            if (!success)
            {
                var title = localizationService.GetErrorString("UnsupportedOSUpdateTitle");
                var msg = localizationService.GetErrorString("UnsupportedOSUpdateText");
                await dialogService.ShowStandardDialogAsWindowAsync(
                    title,
                    msg,
                    MyButtonEnum.Ok,
                    MyIcon.Error
                );
                return;
            }

            var fi = new FileInfo(updateArchive!);

            // Берём сохранённые настройки пользователя, а не значения по умолчанию,
            // иначе обновление перезапишет settings.json.
            var settings = configurationManager.Load();
            settings.LastUpdateCheck = DateTime.Now.Date;
            configurationManager.SaveSettings(settings);
            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            // Папка программы, а не рабочая папка процесса (её меняет ярлык или запуск из консоли).
            // Без завершающего разделителя: иначе "C:\App\" в аргументах экранирует кавычку.
            var curDir = AppContext.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar
            );

            var updaterAsm = Assembly.GetAssembly(typeof(Setup.Updater));
            var updName = updaterAsm!.GetName().Name;
            var updPath = Path.Combine(
                curDir,
                $"{updName}{SetupWindowsOrLinuxExtension(isWindows)}"
            );

            var tempUpdater = Path.Combine(
                curDir,
                Path.GetFileNameWithoutExtension(updPath) + "_tmp" + Path.GetExtension(updPath)
            );

            File.Copy(updPath, tempUpdater, true);

            var finalFileName = Path.Combine(
                curDir,
                $"{Assembly.GetEntryAssembly().GetName().Name}{SetupWindowsOrLinuxExtension(isWindows)}"
            );

            var updateDir = Path.Combine(curDir);

            var psi = new ProcessStartInfo
            {
                FileName = tempUpdater,
                // Последний аргумент: id процесса, обновлятор дождётся его завершения.
                Arguments = $"\"{updateArchive}\" \"{updateDir}\" \"{finalFileName}\" {Environment.ProcessId}",
                UseShellExecute = false,
            };

            Process.Start(psi);
            Environment.Exit(0);
        }
        catch (HttpRequestException e)
        {
            logger.LogError(e.Message);
            await ShowErrorAsync("NetworkErrorTitle", "NetworkErrorText");
        }
        catch (Exception e)
        {
            logger.LogError(e.Message);
            await ShowErrorAsync("UnknownErrorTitle", "UnknownErrorText", e.Message);
        }
    }

    private static string SetupWindowsOrLinuxExtension(bool check)
    {
        return check ? ".exe" : "";
    }

    private async Task ShowErrorAsync(string titleKey, string msgKey, string? extra = null)
    {
        var title = localizationService.GetErrorString(titleKey);
        var msg = localizationService.GetErrorString(msgKey);
        if (extra != null)
            msg += $"\n\n{extra}";

        await dialogService.ShowStandardDialogAsWindowAsync(
            title,
            msg,
            MyButtonEnum.Ok,
            MyIcon.Error
        );
    }
}
