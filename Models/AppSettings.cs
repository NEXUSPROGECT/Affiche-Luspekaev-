using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>Общие настройки программы (хранятся отдельно от афиши).</summary>
public sealed class AppSettings : ObservableObject
{
    private double _pageWidthMm = 210;
    private string _theatreName = "";
    private string _theatreFullName = "";
    private string _ministryLine = "";
    private string _footerNote = "Билеты в кассе и на сайте театра";
    private string _adminPhones = "";
    private string _boxOfficePhones = "";
    private string _website = "";
    private string _ticketsUrl = "";
    private string _maxUrl = "";
    private string _vkUrl = "";
    private bool _qrForVk = true;
    private string _lastFilePath = "";
    private PosterLayout _layoutMode = PosterLayout.BookletA5;
    private BookletOrientation _sheetOrientation = BookletOrientation.Portrait;
    private bool _qrForTickets = true;
    private bool _qrForWebsite = true;
    private bool _qrForMax = true;
    private bool _qrForCustom;
    private string _qrCustomCaption = "";
    private string _updateRepository = "";

    /// <summary>Настройки дней недели: количество слотов и время показа.</summary>
    public ObservableCollection<WeekdaySetting> Weekdays { get; set; } = WeekdaySetting.CreateDefaults();

    /// <summary>Вариант вёрстки PDF: A5-буклет 2×2 на A4 или прежний календарь A4.</summary>
    public PosterLayout LayoutMode
    {
        get => _layoutMode;
        set
        {
            if (Set(ref _layoutMode, value))
            {
                RaisePropertyChanged(nameof(IsBooklet));
                RaisePropertyChanged(nameof(IsPortraitBooklet));
                RaisePropertyChanged(nameof(LayoutPageWidthMm));
                RaisePropertyChanged(nameof(LayoutPageHeightMm));
            }
        }
    }

    /// <summary>Ориентация листа A4 для буклета.</summary>
    public BookletOrientation SheetOrientation
    {
        get => _sheetOrientation;
        set
        {
            if (Set(ref _sheetOrientation, value))
            {
                RaisePropertyChanged(nameof(IsPortraitBooklet));
                RaisePropertyChanged(nameof(LayoutPageWidthMm));
                RaisePropertyChanged(nameof(LayoutPageHeightMm));
            }
        }
    }

    /// <summary>Ширина страницы PDF для календарного варианта, мм.</summary>
    public double PageWidthMm
    {
        get => _pageWidthMm;
        set
        {
            if (Set(ref _pageWidthMm, Math.Clamp(value, 100, 500)))
            {
                RaisePropertyChanged(nameof(PageWidthMmText));
                RaisePropertyChanged(nameof(LayoutPageWidthMm));
            }
        }
    }

    /// <summary>Короткое название театра.</summary>
    public string TheatreName
    {
        get => _theatreName;
        set => Set(ref _theatreName, value);
    }

    /// <summary>Полное официальное название театра для шапки буклета.</summary>
    public string TheatreFullName
    {
        get => _theatreFullName;
        set => Set(ref _theatreFullName, value);
    }

    /// <summary>Надзаголовок: министерство или учредитель.</summary>
    public string MinistryLine
    {
        get => _ministryLine;
        set => Set(ref _ministryLine, value);
    }

    /// <summary>Строка в нижней части календарной афиши.</summary>
    public string FooterNote
    {
        get => _footerNote;
        set => Set(ref _footerNote, value);
    }

    /// <summary>Телефоны администраторов — по одному в строке.</summary>
    public string AdminPhones
    {
        get => _adminPhones;
        set => Set(ref _adminPhones, value);
    }

    /// <summary>Телефоны кассы — по одному в строке.</summary>
    public string BoxOfficePhones
    {
        get => _boxOfficePhones;
        set => Set(ref _boxOfficePhones, value);
    }

    public string Website
    {
        get => _website;
        set => Set(ref _website, value);
    }

    public string TicketsUrl
    {
        get => _ticketsUrl;
        set => Set(ref _ticketsUrl, value);
    }

    public string MaxUrl
    {
        get => _maxUrl;
        set => Set(ref _maxUrl, value);
    }

    public string VkUrl
    {
        get => _vkUrl;
        set => Set(ref _vkUrl, value);
    }

    /// <summary>Печатать QR на ссылку «Билеты онлайн».</summary>
    public bool QrForTickets
    {
        get => _qrForTickets;
        set => Set(ref _qrForTickets, value);
    }

    /// <summary>Печатать QR на сайт театра.</summary>
    public bool QrForWebsite
    {
        get => _qrForWebsite;
        set => Set(ref _qrForWebsite, value);
    }

    /// <summary>Печатать QR на MAX.</summary>
    public bool QrForMax
    {
        get => _qrForMax;
        set => Set(ref _qrForMax, value);
    }

    /// <summary>Печатать QR на ВКонтакте.</summary>
    public bool QrForVk
    {
        get => _qrForVk;
        set => Set(ref _qrForVk, value);
    }

    /// <summary>Печатать свой QR из файла qr.png в папке шаблона.</summary>
    public bool QrForCustom
    {
        get => _qrForCustom;
        set => Set(ref _qrForCustom, value);
    }

    /// <summary>Подпись под своим QR-кодом.</summary>
    public string QrCustomCaption
    {
        get => _qrCustomCaption;
        set => Set(ref _qrCustomCaption, value);
    }

    /// <summary>Последний открытый файл афиши.</summary>
    public string LastFilePath
    {
        get => _lastFilePath;
        set => Set(ref _lastFilePath, value);
    }

    /// <summary>Репозиторий GitHub для проверки обновлений: «владелец/репозиторий».</summary>
    public string UpdateRepository
    {
        get => _updateRepository;
        set => Set(ref _updateRepository, value);
    }

    [JsonIgnore]
    public bool IsBooklet => LayoutMode == PosterLayout.BookletA5;

    [JsonIgnore]
    public bool IsPortraitBooklet => IsBooklet && SheetOrientation == BookletOrientation.Portrait;

    [JsonIgnore]
    public double LayoutPageWidthMm => IsBooklet
        ? (IsPortraitBooklet ? 210 : 297)
        : PageWidthMm;

    [JsonIgnore]
    public double LayoutPageHeightMm => IsBooklet
        ? (IsPortraitBooklet ? 297 : 210)
        : 0;

    [JsonIgnore]
    public string PageWidthMmText
    {
        get => _pageWidthMm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        set
        {
            if (double.TryParse(value.Replace(',', '.'),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var result))
            {
                PageWidthMm = result;
            }
        }
    }

    public WeekdaySetting ForDay(DayOfWeek day)
        => Weekdays.FirstOrDefault(w => w.Day == day) ?? WeekdaySetting.CreateDefault(day);

    public int DefaultSlotsFor(DayOfWeek day) => ForDay(day).SlotCount;

    public string TimeFor(DayOfWeek day, int slotIndex) => ForDay(day).TimeForIndex(slotIndex);

    /// <summary>Приводит настройки в согласованный вид (после чтения из файла).</summary>
    public void Normalize()
    {
        Weekdays ??= new ObservableCollection<WeekdaySetting>();

        var existing = Weekdays
            .Where(w => w is not null)
            .GroupBy(w => w.Day)
            .ToDictionary(g => g.Key, g => g.First());

        var ordered = new List<WeekdaySetting>();
        foreach (var day in new[]
                 {
                     DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                     DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
                 })
        {
            if (!existing.TryGetValue(day, out var setting))
            {
                setting = WeekdaySetting.CreateDefault(day);
            }
            else
            {
                setting.SyncTimes();
            }

            ordered.Add(setting);
        }

        if (Weekdays.Count == ordered.Count && Weekdays.SequenceEqual(ordered))
            return;

        Weekdays.Clear();
        foreach (var setting in ordered)
            Weekdays.Add(setting);
    }
}
