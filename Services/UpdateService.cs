using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Afisha.Services;

/// <summary>Информация о доступном релизе на GitHub.</summary>
public sealed record UpdateInfo(
    Version Version,
    string Tag,
    string? DownloadUrl,
    string? DownloadName,
    string? Notes);

/// <summary>
/// Заготовка автообновления через GitHub Releases.
///
/// Как это работает:
///  1. Программа запрашивает последний опубликованный релиз репозитория.
///  2. Сравнивает tag_name (например, v1.4.1) с версией сборки.
///  3. Если версия новее — скачивает приложенный к релизу Affiche Luspekaev.exe.
///  4. Отдельный PowerShell-скрипт ждёт закрытия программы, заменяет exe
///     и запускает новую версию.
///
/// Для работы достаточно указать репозиторий в настройках (владелец/репозиторий)
/// или заполнить <see cref="DefaultRepository"/>. К релизу нужно прикладывать
/// собранный файл Affiche Luspekaev.exe.
/// </summary>
public static class UpdateService
{
    /// <summary>
    /// Репозиторий по умолчанию. Оставьте пустым, чтобы адрес задавался
    /// в настройках программы. Пример: "my-theatre/afisha".
    /// </summary>
    public const string DefaultRepository = "";

    private static readonly HttpClient Http = CreateHttpClient();

    /// <summary>Версия текущей сборки.</summary>
    public static Version CurrentVersion
        => typeof(UpdateService).Assembly.GetName().Version ?? new Version(1, 0);

    /// <summary>Версия для показа пользователю: 1.4.0.</summary>
    public static string CurrentVersionText => CurrentVersion.ToString(3);

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        // GitHub требует User-Agent и рекомендует этот Accept для REST API.
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AfficheLuspekaev-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        return client;
    }

    /// <summary>Проверяет последний релиз. Возвращает null, если релизов ещё нет.</summary>
    public static async Task<UpdateInfo?> CheckAsync(string repository, CancellationToken cancellationToken = default)
    {
        var (owner, repo) = SplitRepository(repository);
        var url = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";

        using var response = await Http.GetAsync(url, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException(
                "Репозиторий или опубликованный релиз не найден.\n" +
                "Проверьте адрес «владелец/репозиторий» и наличие релиза на GitHub.");
        }

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new InvalidOperationException(
                "GitHub временно ограничил запросы (лимит без авторизации).\n" +
                "Попробуйте позже.");
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var root = document.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagElement)
            ? tagElement.GetString() ?? ""
            : "";

        var version = ParseVersion(tag)
                      ?? throw new InvalidOperationException(
                          "В релизе не указана понятная версия. Используйте тег вида v1.4.0.");

        var notes = root.TryGetProperty("body", out var bodyElement)
            ? bodyElement.GetString()
            : null;

        string? downloadUrl = null;
        string? downloadName = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            var exeAssets = assets.EnumerateArray()
                .Where(a => a.ValueKind == JsonValueKind.Object)
                .Where(a => (GetString(a, "name") ?? "").EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var preferred = exeAssets.FirstOrDefault(a =>
                string.Equals(GetString(a, "name"), "Affiche Luspekaev.exe", StringComparison.OrdinalIgnoreCase));

            if (preferred.ValueKind != JsonValueKind.Object && exeAssets.Count > 0)
                preferred = exeAssets[0];

            if (preferred.ValueKind == JsonValueKind.Object)
            {
                downloadUrl = GetString(preferred, "browser_download_url");
                downloadName = GetString(preferred, "name");
            }
        }

        return new UpdateInfo(version, tag, downloadUrl, downloadName, notes);
    }

    /// <summary>Скачивает новый exe во временную папку и возвращает путь к нему.</summary>
    public static async Task<string> DownloadAsync(
        string url,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var target = Path.Combine(
            Path.GetTempPath(),
            $"AfficheLuspekaev-update-{Guid.NewGuid():N}.exe");

        using var response = await Http.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var file = new FileStream(
            target, FileMode.CreateNew, FileAccess.Write, FileShare.None);

        var buffer = new byte[81920];
        long received = 0;
        int read;

        while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                   .ConfigureAwait(false)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            received += read;

            if (total is > 0)
                progress?.Report((double)received / total.Value);
        }

        return target;
    }

    /// <summary>
    /// Запускает отдельный скрипт обновления: он дождётся закрытия программы,
    /// заменит exe и запустит его снова. Вызывающий код должен завершить приложение.
    /// </summary>
    public static void ApplyAndRestart(string downloadedExe)
    {
        var currentExe = Environment.ProcessPath
                         ?? throw new InvalidOperationException("Не удалось определить путь к программе.");

        var backupExe = currentExe + ".old";
        var script = Path.Combine(
            Path.GetTempPath(),
            $"affiche-luspekaev-update-{Guid.NewGuid():N}.ps1");

        var content = $$"""
$ErrorActionPreference = 'Stop'

# Ждём, пока текущая программа закроется и освободит exe.
while (Get-Process -Id {{Environment.ProcessId}} -ErrorAction SilentlyContinue) {
    Start-Sleep -Milliseconds 400
}

$target = '{{Escape(currentExe)}}'
$new    = '{{Escape(downloadedExe)}}'
$backup = '{{Escape(backupExe)}}'

try {
    if (Test-Path -LiteralPath $backup) {
        Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue
    }

    Move-Item -LiteralPath $target -Destination $backup -Force
    Copy-Item -LiteralPath $new -Destination $target -Force
    Remove-Item -LiteralPath $new -Force -ErrorAction SilentlyContinue
    Start-Process -FilePath $target
}
catch {
    # Возвращаем старую версию, если замена не удалась.
    if ((Test-Path -LiteralPath $backup) -and -not (Test-Path -LiteralPath $target)) {
        Move-Item -LiteralPath $backup -Destination $target -Force -ErrorAction SilentlyContinue
    }
    Start-Process -FilePath $target
}
finally {
    Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
}
""";

        // UTF-8 с BOM, чтобы Windows PowerShell корректно прочитал кириллицу в путях.
        File.WriteAllText(script, content, new UTF8Encoding(true));

        Process.Start(new ProcessStartInfo(
            "powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private static (string Owner, string Repo) SplitRepository(string repository)
    {
        var value = (repository ?? "").Trim().TrimEnd('/');

        // Разрешаем вставить и полный адрес https://github.com/owner/repo.
        if (value.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            value = uri.AbsolutePath.Trim('/');
        }

        var parts = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            throw new InvalidOperationException(
                "Укажите репозиторий в формате «владелец/репозиторий».\n" +
                "Например: my-theatre/afisha");
        }

        return (parts[0], parts[1]);
    }

    private static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return null;

        var match = Regex.Match(tag, @"\d+(?:\.\d+){1,3}");
        if (!match.Success)
            return null;

        return Version.TryParse(match.Value, out var version) ? version : null;
    }

    private static string? GetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Escape(string value) => value.Replace("'", "''");
}
