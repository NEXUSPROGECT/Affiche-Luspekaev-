using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Afisha.Models;
using HandlebarsDotNet;

namespace Afisha.Services;

/// <summary>Собирает HTML из внешнего шаблона и данных афиши.</summary>
public sealed class PosterRenderer
{
    private readonly TemplateService _templates;
    private readonly QrCodeService _qr = new();

    public PosterRenderer(TemplateService templates) => _templates = templates;

    public string PreviewPath => AppPaths.PreviewFile;

    /// <summary>Записывает готовый HTML в файл предпросмотра. Возвращает путь к файлу.</summary>
    public string Render(PosterDocument document, AppSettings settings)
    {
        var html = settings.LayoutMode == PosterLayout.BookletA5
            ? ApplyAppearance(BuildBookletHtml(document, settings), settings)
            : BuildCalendarHtml(document, settings);

        WritePreview(html);
        return PreviewPath;
    }

    private string BuildCalendarHtml(PosterDocument document, AppSettings settings)
    {
        var template = File.ReadAllText(_templates.HtmlPath, Encoding.UTF8);
        var compiled = Handlebars.Compile(template);
        return compiled(BuildModel(document, settings));
    }

    private string BuildBookletHtml(PosterDocument document, AppSettings settings)
    {
        var template = File.ReadAllText(_templates.BookletHtmlPath, Encoding.UTF8);
        var compiled = Handlebars.Compile(template);
        return compiled(BuildBookletModel(document, settings));
    }

    /// <summary>
    /// Добавляет в готовый HTML настройки оформления из приложения.
    /// Так шаблон можно менять как угодно, а базовые настройки продолжают работать.
    /// </summary>
    private static string ApplyAppearance(string html, AppSettings settings)
    {
        var css = BuildAppearanceCss(settings);
        var style = $"<style id=\"afisha-appearance\">\n{css}</style>\n";
        var headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);

        return headEnd >= 0
            ? html.Insert(headEnd, style)
            : style + html;
    }

    private static string BuildAppearanceCss(AppSettings settings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("/* Оформление из настроек приложения */");
        sb.Append(":root { --afisha-entry-scale: ")
          .Append(settings.EntryTextScale.ToString("0.00", CultureInfo.InvariantCulture))
          .Append("; --afisha-header-scale: ")
          .Append(settings.HeaderTextScale.ToString("0.00", CultureInfo.InvariantCulture))
          .Append("; --afisha-text-scale: ")
          .Append(settings.EntryTextScale.ToString("0.00", CultureInfo.InvariantCulture))
          .AppendLine("; }");

        var header = ToCss(settings.HeaderAlignment);
        sb.Append("body .bhead { text-align: ").Append(header).AppendLine("; }");

        var (logoLeft, logoRight) = settings.HeaderAlignment switch
        {
            BlockAlignment.Left => ("0", "auto"),
            BlockAlignment.Right => ("auto", "0"),
            _ => ("auto", "auto")
        };
        sb.Append("body .bhead__emblem { margin-left: ").Append(logoLeft)
          .Append("; margin-right: ").Append(logoRight).AppendLine("; }");

        if (settings.HeaderAlignment != BlockAlignment.Center)
            sb.AppendLine("body .bhead__kicker, body .bhead__sub, body .bhead__title { text-indent: 0; }");

        sb.Append("body .entry__date { justify-content: ").Append(ToFlex(settings.DateAlignment)).AppendLine("; }");

        if (settings.CompactSpacing)
        {
            sb.AppendLine("body .entries { margin-top: 1.5mm; }");
            sb.AppendLine("body .entry { padding: .9mm 0 .8mm; }");
            sb.AppendLine("body .perf { margin-top: .35mm; }");
            sb.AppendLine("body .perf__stage { margin-bottom: .1mm; }");
            sb.AppendLine("body .perf__author { margin-bottom: 0; }");
            sb.AppendLine("body .perf__title { line-height: 1.14; }");
            sb.AppendLine("body .perf__meta { line-height: 1.12; }");
            sb.AppendLine("body .perf__desc { margin-top: .15mm; line-height: 1.18; }");
        }

        var contacts = ToCss(settings.ContactsAlignment);
        sb.Append("body .contacts__info { text-align: ").Append(contacts).AppendLine("; }");

        var qr = ToCss(settings.QrAlignment);
        sb.Append("body .contacts__hint { text-align: ").Append(qr).AppendLine("; }");
        sb.Append("body .contacts__qrs { justify-content: ").Append(ToFlex(settings.QrAlignment)).AppendLine("; }");

        return sb.ToString();
    }

    private static string ToCss(BlockAlignment alignment) => alignment switch
    {
        BlockAlignment.Left => "left",
        BlockAlignment.Right => "right",
        _ => "center"
    };

    private static string ToFlex(BlockAlignment alignment) => alignment switch
    {
        BlockAlignment.Left => "flex-start",
        BlockAlignment.Right => "flex-end",
        _ => "center"
    };

    /// <summary>Страница с сообщением об ошибке шаблона (чтобы не показывать пустоту).</summary>
    public string WriteError(string message)
    {
        var safe = System.Net.WebUtility.HtmlEncode(message);
        var html = $$"""
        <!DOCTYPE html>
        <html lang="ru">
        <head>
        <meta charset="utf-8">
        <style>
          html,body{margin:0;height:100%;}
          body{display:flex;align-items:center;justify-content:center;background:#f3efe6;
               font-family:"Segoe UI",Arial,sans-serif;color:#3b332a;padding:40px;}
          .box{max-width:640px;background:#fffdf8;border:1px solid #e0d8c9;border-radius:12px;
               padding:28px 32px;box-shadow:0 10px 30px rgba(40,30,15,.08);}
          h2{margin:0 0 10px;font-size:18px;color:#8e2323;}
          p{margin:0 0 12px;line-height:1.5;font-size:14px;}
          pre{white-space:pre-wrap;background:#f7f2e8;border:1px solid #e6ddcd;border-radius:8px;
              padding:12px;font-size:12px;line-height:1.45;color:#5c5245;overflow:auto;}
          code{background:#f2ece0;padding:1px 5px;border-radius:4px;}
        </style>
        </head>
        <body>
        <div class="box">
          <h2>Не получилось собрать афишу</h2>
          <p>В шаблоне или CSS есть ошибка. Исправьте файлы
             <code>poster.*</code> (календарь) или <code>booklet.*</code> (буклет)
             в папке шаблона — предпросмотр обновится сам.</p>
          <pre>{{safe}}</pre>
        </div>
        </body>
        </html>
        """;

        WritePreview(html);
        return PreviewPath;
    }

    private void WritePreview(string html)
    {
        var dir = Path.GetDirectoryName(PreviewPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(PreviewPath, html, new UTF8Encoding(false));
    }

    public static PosterTemplateModel BuildModel(PosterDocument document, AppSettings settings)
    {
        var from = document.DateFrom.Date;
        var to = document.DateTo.Date;
        if (to < from)
            (from, to) = (to, from);

        var dayMap = document.Days
            .Where(d => d.Date.Date >= from && d.Date.Date <= to)
            .GroupBy(d => d.Date.Date)
            .ToDictionary(g => g.Key, g => BuildDay(g.First(), settings));

        var days = dayMap.OrderBy(pair => pair.Key)
            .Select(pair => pair.Value)
            .ToList();

        var usedIds = document.Days
            .Where(d => d.Date.Date >= from && d.Date.Date <= to)
            .SelectMany(d => d.Slots)
            .Where(s => s.HasPerformance)
            .Select(s => s.PerformanceId ?? s.Performance?.Id)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .ToHashSet();

        var repertoire = document.Performances
            .Where(p => usedIds.Contains(p.Id) && !string.IsNullOrWhiteSpace(p.Name))
            .OrderBy(p => p.Name, StringComparer.CurrentCulture)
            .Select(BuildPerformance)
            .ToList();

        var model = new PosterTemplateModel
        {
            title = document.Title,
            asset_version = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
            theatre = string.IsNullOrWhiteSpace(settings.TheatreFullName) ? (settings.TheatreName ?? "").Trim() : settings.TheatreFullName.Trim(),
            footer_note = settings.FooterNote ?? "",
            month_name = RussianDate.MonthNameGenitive(from.Month),
            month_name_cap = RussianDate.MonthName(from.Month),
            year = from.Year == to.Year ? from.Year.ToString() : $"{from.Year}–{to.Year}",
            month_title = BuildMonthTitle(from, to),
            date_range = BuildDateRange(from, to),
            generated_at = DateTime.Now.ToString("d MMMM yyyy, HH:mm"),
            generated_date = DateTime.Now.ToString("dd.MM.yyyy"),
            page_width_mm = settings.PageWidthMm,
            days_count = days.Count,
            filled_slots = days.Sum(d => d.slots.Count(s => s.has_performance)),
            has_days = days.Count > 0,
            has_performances = document.Performances.Any(p => !string.IsNullOrWhiteSpace(p.Name)),
            has_repertoire = repertoire.Count > 0,
            weekday_names = RussianDate.WeekdaysShort.ToList(),
            days = days,
            weeks = BuildWeeks(dayMap, from, to),
            performances = document.Performances
                .Where(p => !string.IsNullOrWhiteSpace(p.Name))
                .OrderBy(p => p.Name, StringComparer.CurrentCulture)
                .Select(BuildPerformance)
                .ToList(),
            repertoire = repertoire
        };

        return model;
    }

    private static DayTemplateModel BuildDay(DayPoster day, AppSettings settings)
    {
        var date = day.Date.Date;
        var slots = day.Slots
            .Select((slot, index) => BuildSlot(slot, index,
                ResolveTime(slot, settings, date.DayOfWeek, index)))
            .ToList();

        var classes = new List<string> { "day" };
        if (day.IsWeekend) classes.Add("day--weekend");
        if (day.IsSunday) classes.Add("day--sunday");
        if (date == DateTime.Today) classes.Add("day--today");

        return new DayTemplateModel
        {
            number = date.Day,
            number_padded = date.Day.ToString("00"),
            weekday = RussianDate.WeekdayName(date.DayOfWeek),
            weekday_short = RussianDate.WeekdayShort(date.DayOfWeek),
            month = RussianDate.MonthNameGenitive(date.Month),
            month_short = RussianDate.MonthNameShort(date.Month),
            year = date.Year.ToString(),
            date = date.ToString("dd.MM.yyyy"),
            iso = date.ToString("yyyy-MM-dd"),
            classes = string.Join(' ', classes),
            is_weekend = day.IsWeekend,
            is_sunday = day.IsSunday,
            is_today = date == DateTime.Today,
            is_empty = false,
            has_slots = slots.Any(s => s.has_performance),
            slots_count = slots.Count,
            slots = slots
        };
    }

    private static SlotTemplateModel BuildSlot(Slot slot, int index, string time)
    {
        var performance = slot.Performance;
        var author = performance?.Author?.Trim() ?? "";
        var (genre, age) = SplitAge(performance?.Genre, performance?.Age);
        var duration = performance?.Duration?.Trim() ?? "";
        var description = performance?.Description?.Trim() ?? "";
        var meta = JoinMeta(JoinGenreAge(genre, age), duration);
        if (performance is not null && ShowsIntermission(performance, duration))
            meta = AppendIntermission(meta);

        return new SlotTemplateModel
        {
            index = index + 1,
            performance_name = performance?.Name?.Trim() ?? "",
            performance_author = author,
            performance_genre = genre,
            performance_duration = duration,
            performance_description = description,
            meta = meta,
            time = time ?? "",
            has_performance = slot.HasPerformance,
            has_author = author.Length > 0,
            has_genre = genre.Length > 0,
            has_duration = duration.Length > 0,
            has_description = description.Length > 0,
            has_meta = meta.Length > 0,
            has_time = !string.IsNullOrWhiteSpace(time),
            is_empty = !slot.HasPerformance,
            classes = slot.HasPerformance ? "slot slot--filled" : "slot slot--empty"
        };
    }

    private static PerformanceTemplateModel BuildPerformance(Performance performance)
    {
        var author = performance.Author?.Trim() ?? "";
        var (genre, age) = SplitAge(performance.Genre, performance.Age);
        var duration = performance.Duration?.Trim() ?? "";
        var description = performance.Description?.Trim() ?? "";
        var meta = JoinMeta(JoinGenreAge(genre, age), duration);
        if (ShowsIntermission(performance, duration))
            meta = AppendIntermission(meta);

        return new PerformanceTemplateModel
        {
            name = performance.Name?.Trim() ?? "",
            author = author,
            genre = genre,
            duration = duration,
            description = description,
            meta = meta,
            has_author = author.Length > 0,
            has_genre = genre.Length > 0,
            has_duration = duration.Length > 0,
            has_description = description.Length > 0,
            has_meta = meta.Length > 0
        };
    }

    private static string JoinMeta(string genre, string duration)
    {
        if (genre.Length > 0 && duration.Length > 0)
            return $"{genre} · {duration}";

        return genre.Length > 0 ? genre : duration;
    }

    private static bool ShowsIntermission(Performance? performance, string duration)
        => performance?.HasIntermission == true &&
           !duration.Contains("антракт", StringComparison.OrdinalIgnoreCase);

    private static string AppendIntermission(string meta)
        => meta.Length > 0 ? $"{meta} · с антрактом" : "с антрактом";

    private static string JoinGenreAge(string genre, string age)
    {
        if (genre.Length > 0 && age.Length > 0)
            return $"{genre} {age}";

        return genre.Length > 0 ? genre : age;
    }

    /// <summary>
    /// Возраст можно хранить отдельным полем. Для старых данных, где он вписан
    /// в конец жанра («балет 6+»), аккуратно отделяем его при выводе.
    /// </summary>
    private static (string Genre, string Age) SplitAge(string? genre, string? age)
    {
        var g = (genre ?? "").Trim();
        var a = (age ?? "").Trim();

        if (a.Length > 0 || g.Length == 0)
            return (g, a);

        var match = Regex.Match(g, @"^(?<genre>.*?)\s*(?<age>\d{1,2}\+)\s*$");
        if (match.Success && match.Groups["genre"].Value.Trim().Length > 0)
            return (match.Groups["genre"].Value.Trim(), match.Groups["age"].Value);

        return (g, "");
    }

    private static string BuildMonthTitle(DateTime from, DateTime to)
    {
        if (from.Year == to.Year && from.Month == to.Month)
            return $"{RussianDate.MonthName(from.Month)} {from.Year}";

        if (from.Year == to.Year)
            return $"{RussianDate.MonthName(from.Month)} — {RussianDate.MonthName(to.Month)} {from.Year}";

        return $"{RussianDate.MonthName(from.Month)} {from.Year} — {RussianDate.MonthName(to.Month)} {to.Year}";
    }

    private static string BuildDateRange(DateTime from, DateTime to)
    {
        if (from.Year == to.Year && from.Month == to.Month)
            return $"{from.Day} — {to.Day} {RussianDate.MonthNameGenitive(from.Month)} {from.Year}";

        if (from.Year == to.Year)
            return $"{from.Day} {RussianDate.MonthNameGenitive(from.Month)} — {to.Day} {RussianDate.MonthNameGenitive(to.Month)} {from.Year}";

        return $"{from.Day} {RussianDate.MonthNameGenitive(from.Month)} {from.Year} — {to.Day} {RussianDate.MonthNameGenitive(to.Month)} {to.Year}";
    }

    private static List<WeekTemplateModel> BuildWeeks(
        Dictionary<DateTime, DayTemplateModel> days, DateTime from, DateTime to)
    {
        var weeks = new List<WeekTemplateModel>();
        var current = new List<DayTemplateModel>();
        var index = 0;

        // Пустые ячейки до первого дня, чтобы неделя начиналась с понедельника.
        var lead = RussianDate.MondayFirstIndex(from.DayOfWeek);
        for (var i = 0; i < lead; i++)
            current.Add(EmptyDay());

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            current.Add(days.TryGetValue(date, out var day) ? day : EmptyDay());

            if (current.Count == 7)
            {
                weeks.Add(new WeekTemplateModel { index = index++, days = current });
                current = new List<DayTemplateModel>();
            }
        }

        if (current.Count > 0)
        {
            while (current.Count < 7)
                current.Add(EmptyDay());

            weeks.Add(new WeekTemplateModel { index = index, days = current });
        }

        return weeks;
    }

    private static DayTemplateModel EmptyDay() => new()
    {
        is_empty = true,
        classes = "day day--placeholder",
        slots = new List<SlotTemplateModel>()
    };

    // ---------- Буклет A5: список дат, две стороны ----------

    private BookletTemplateModel BuildBookletModel(PosterDocument document, AppSettings settings)
    {
        var from = document.DateFrom.Date;
        var to = document.DateTo.Date;
        if (to < from)
            (from, to) = (to, from);

        var entries = BuildBookletEntries(document, settings, from, to);
        var contacts = BuildBookletContacts(settings);

        var front = new BookletSideModel
        {
            role = "front",
            is_front = true,
            month_title = BuildMonthTitle(from, to),
            month_name_cap = RussianDate.MonthName(from.Month),
            year = from.Year == to.Year ? from.Year.ToString() : $"{from.Year}–{to.Year}",
            date_range = BuildDateRange(from, to),
            ministry = (settings.MinistryLine ?? "").Trim(),
            theatre_full = (settings.TheatreFullName ?? "").Trim(),
            theatre = string.IsNullOrWhiteSpace(settings.TheatreFullName) ? (settings.TheatreName ?? "").Trim() : settings.TheatreFullName.Trim(),
            entries = entries,
            has_entries = entries.Count > 0,
            contacts = new BookletContactsModel(),
            page_label = "1 / 2"
        };

        var back = new BookletSideModel
        {
            role = "back",
            is_back = true,
            month_title = front.month_title,
            month_name_cap = front.month_name_cap,
            year = front.year,
            date_range = front.date_range,
            ministry = front.ministry,
            theatre_full = front.theatre_full,
            theatre = front.theatre,
            entries = entries,
            has_entries = entries.Count > 0,
            contacts = contacts,
            page_label = "2 / 2"
        };

        return new BookletTemplateModel
        {
            sides = new List<BookletSideModel> { front, back },
            asset_version = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
            generated_at = DateTime.Now.ToString("d MMMM yyyy, HH:mm"),
            portrait = settings.IsPortraitBooklet,
            page_width_mm = settings.LayoutPageWidthMm,
            page_height_mm = settings.LayoutPageHeightMm,
            logo_version = File.Exists(_templates.LogoPath)
                ? File.GetLastWriteTimeUtc(_templates.LogoPath).Ticks.ToString()
                : ""
        };
    }

    private static List<BookletEntryModel> BuildBookletEntries(
        PosterDocument document, AppSettings settings, DateTime from, DateTime to)
    {
        var entries = new List<BookletEntryModel>();

        foreach (var day in document.Days
                     .Where(d => d.Date.Date >= from && d.Date.Date <= to)
                     .OrderBy(d => d.Date.Date))
        {
            var performances = new List<BookletPerformanceModel>();

            for (var i = 0; i < day.Slots.Count; i++)
            {
                var slot = day.Slots[i];
                if (!slot.HasPerformance)
                    continue;

                var performance = slot.Performance!;
                var time = ResolveTime(slot, settings, day.Date.DayOfWeek, i);
                var author = (performance.Author ?? "").Trim();
                var (genre, age) = SplitAge(performance.Genre, performance.Age);
                var duration = (performance.Duration ?? "").Trim();
                var description = settings.ShowDescriptions
                    ? (performance.Description ?? "").Trim()
                    : "";
                var stage = (performance.Stage ?? "").Trim();

                performances.Add(new BookletPerformanceModel
                {
                    time = time,
                    title = (performance.Name ?? "").Trim(),
                    author = author,
                    genre = genre,
                    age = age,
                    duration = duration,
                    description = description,
                    stage = stage,
                    has_time = !string.IsNullOrWhiteSpace(time),
                    has_author = author.Length > 0,
                    has_genre = genre.Length > 0,
                    has_age = age.Length > 0,
                    has_duration = duration.Length > 0,
                    has_description = description.Length > 0,
                    has_stage = stage.Length > 0,
                    is_premiere = performance.IsPremiere,
                    has_intermission = ShowsIntermission(performance, duration),
                    author_in_meta = settings.AuthorInMeta,
                    time_align = ToCss(settings.TimeAlignment),
                    stage_align = ToCss(settings.StageAlignment),
                    author_align = ToCss(settings.AuthorAlignment),
                    title_align = ToCss(settings.TitleAlignment),
                    meta_align = ToCss(settings.MetaAlignment),
                    desc_align = ToCss(settings.DescriptionAlignment)
                });
            }

            if (performances.Count == 0)
                continue;

            entries.Add(new BookletEntryModel
            {
                number_padded = day.Date.Day.ToString("00"),
                weekday = RussianDate.WeekdayName(day.Date.DayOfWeek),
                performances = performances,
                has_performances = true
            });
        }

        return entries;
    }

    private BookletContactsModel BuildBookletContacts(AppSettings settings)
    {
        var admin = SplitContactLines(settings.AdminPhones);
        var box = SplitContactLines(settings.BoxOfficePhones);
        var website = (settings.Website ?? "").Trim();
        var tickets = (settings.TicketsUrl ?? "").Trim();
        var max = (settings.MaxUrl ?? "").Trim();
        var vk = (settings.VkUrl ?? "").Trim();
        var qrItems = _qr.Create(settings, _templates.TemplateDir);
        var qrModels = qrItems
            .Select(item => new BookletQrModel { image = item.Image, caption = item.Caption })
            .ToList();

        return new BookletContactsModel
        {
            admin_lines = admin,
            box_lines = box,
            website = website,
            tickets_url = tickets,
            max_url = max,
            vk_url = vk,
            qrs = qrModels,
            primary_qr = qrModels.FirstOrDefault(),
            secondary_qrs = qrModels.Skip(1).ToList(),
            logo_version = File.Exists(_templates.LogoPath)
                ? File.GetLastWriteTimeUtc(_templates.LogoPath).Ticks.ToString()
                : "",
            has_admin = admin.Count > 0,
            has_box = box.Count > 0,
            has_website = website.Length > 0,
            has_tickets = tickets.Length > 0,
            has_max = max.Length > 0,
            has_vk = vk.Length > 0,
            show_website = website.Length > 0 && !settings.QrForWebsite,
            show_tickets = tickets.Length > 0 && !settings.QrForTickets,
            show_max = max.Length > 0 && !settings.QrForMax,
            show_vk = vk.Length > 0 && !settings.QrForVk,
            has_primary_qr = qrModels.Count > 0,
            has_secondary_qr = qrModels.Count > 1,
            has_qr = qrModels.Count > 0,
            has_contacts = admin.Count > 0 || box.Count > 0 ||
                           website.Length > 0 || tickets.Length > 0 ||
                           max.Length > 0 || vk.Length > 0 || qrModels.Count > 0
        };
    }

    private static string ResolveTime(Slot slot, AppSettings settings, DayOfWeek dayOfWeek, int index)
        => string.IsNullOrWhiteSpace(slot.TimeOverride)
            ? settings.TimeFor(dayOfWeek, index)
            : slot.TimeOverride!.Trim();

    private static List<string> SplitContactLines(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new List<string>();

        return value
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split(new[] { '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();
    }
}
