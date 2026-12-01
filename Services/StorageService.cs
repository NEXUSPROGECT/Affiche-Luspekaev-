using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Afisha.Models;

namespace Afisha.Services;

/// <summary>Чтение и запись локальных JSON-файлов.</summary>
public sealed class StorageService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (settings is not null)
                {
                    settings.Normalize();
                    return settings;
                }
            }
        }
        catch
        {
            // Повреждённый файл настроек не должен мешать запуску.
        }

        return new AppSettings();
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(AppPaths.DataRoot);
        WriteAtomic(AppPaths.SettingsFile, JsonSerializer.Serialize(settings, Options));
    }

    public PosterDocument LoadDocument(string path)
    {
        var json = File.ReadAllText(path);
        var document = JsonSerializer.Deserialize<PosterDocument>(json, Options)
                       ?? throw new InvalidDataException("Файл афиши пуст или повреждён.");

        Normalize(document);
        return document;
    }

    public void SaveDocument(string path, PosterDocument document)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        WriteAtomic(path, JsonSerializer.Serialize(document, Options));
    }

    /// <summary>Приводит загруженный файл в согласованный вид.</summary>
    public static void Normalize(PosterDocument document)
    {
        if (string.IsNullOrWhiteSpace(document.Title))
            document.Title = "Афиша";

        if (document.DateTo < document.DateFrom)
            (document.DateFrom, document.DateTo) = (document.DateTo, document.DateFrom);

        document.Days ??= new();
        document.Performances ??= new();

        var catalog = new Dictionary<Guid, Performance>();
        foreach (var performance in document.Performances)
        {
            if (performance.Id == Guid.Empty)
                performance.Id = Guid.NewGuid();

            catalog[performance.Id] = performance;
        }

        foreach (var day in document.Days)
        {
            day.Slots ??= new();

            foreach (var slot in day.Slots)
            {
                if (slot.PerformanceId is { } id && catalog.TryGetValue(id, out var performance))
                    slot.Performance = performance;
                else
                    slot.Performance = null;
            }
        }
    }

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static void WriteAtomic(string path, string content)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, content, Utf8NoBom);
        File.Move(temp, path, overwrite: true);
    }
}
