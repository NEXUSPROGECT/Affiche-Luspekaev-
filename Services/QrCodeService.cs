using System.IO;
using Afisha.Models;
using QRCoder;

namespace Afisha.Services;

/// <summary>Один готовый QR-код для печати.</summary>
public sealed record QrItem(string Image, string Caption);

/// <summary>Локальная генерация QR-кодов для ссылок театра.</summary>
public sealed class QrCodeService
{
    private readonly Dictionary<string, string> _cache = new();

    /// <summary>Возвращает QR-коды для отмеченных и заполненных ссылок.</summary>
    public List<QrItem> Create(AppSettings settings, string templateDir)
    {
        var items = new List<QrItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddLink(settings.QrForTickets, settings.TicketsUrl, "Купить билет");
        AddLink(settings.QrForWebsite, settings.Website, "Сайт театра");
        AddLink(settings.QrForVk, settings.VkUrl, "ВКонтакте");
        AddLink(settings.QrForMax, settings.MaxUrl, "MAX");

        if (settings.QrForCustom)
        {
            var image = LoadCustomFile(templateDir);
            if (image is not null)
            {
                var caption = string.IsNullOrWhiteSpace(settings.QrCustomCaption)
                    ? "QR-код"
                    : settings.QrCustomCaption.Trim();

                items.Add(new QrItem(image, caption));
            }
        }

        return items;

        void AddLink(bool enabled, string? link, string caption)
        {
            if (!enabled || string.IsNullOrWhiteSpace(link))
                return;

            var text = NormalizeUrl(link.Trim());
            if (!seen.Add(text))
                return;

            var image = CreateForText(text);
            if (image is not null)
                items.Add(new QrItem(image, caption));
        }
    }

    private string? CreateForText(string text)
    {
        var key = "text:" + text;
        if (_cache.TryGetValue(key, out var cached))
            return cached;

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);

        // 16 пикселей на модуль — с запасом для печати QR размером 20–26 мм.
        var png = new PngByteQRCode(data).GetGraphic(16);
        var uri = "data:image/png;base64," + Convert.ToBase64String(png);
        _cache[key] = uri;
        return uri;
    }

    private string? LoadCustomFile(string templateDir)
    {
        var path = Path.Combine(templateDir, "qr.png");
        if (!File.Exists(path))
            return null;

        var key = $"file:{path}:{File.GetLastWriteTimeUtc(path).Ticks}";
        if (_cache.TryGetValue(key, out var cached))
            return cached;

        var bytes = File.ReadAllBytes(path);
        if (bytes.Length == 0)
            return null;

        var uri = "data:image/png;base64," + Convert.ToBase64String(bytes);
        _cache[key] = uri;
        return uri;
    }

    /// <summary>QR должен открывать ссылку, поэтому при необходимости добавляем схему.</summary>
    private static string NormalizeUrl(string text)
    {
        if (text.Contains("://", StringComparison.Ordinal) ||
            text.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        return "https://" + text;
    }
}
