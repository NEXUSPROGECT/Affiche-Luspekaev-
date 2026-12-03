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
    private BookletTextSize _bookletTextSize = BookletTextSize.Normal;
    private BookletTextSize _headerTextSize = BookletTextSize.Normal;
    private BookletTextSize _entryTextSize = BookletTextSize.Normal;
    private bool _headerTextSizeSet;
    private bool _entryTextSizeSet;
    private BlockAlignment _headerAlignment = BlockAlignment.Center;
    private BlockAlignment _dateAlignment = BlockAlignment.Left;
    private BlockAlignment _timeAlignment = BlockAlignment.Right;
    private BlockAlignment _stageAlignment = BlockAlignment.Center;
    private BlockAlignment _authorAlignment = BlockAlignment.Center;
    private BlockAlignment _titleAlignment = BlockAlignment.Center;
    private BlockAlignment _metaAlignment = BlockAlignment.Left;
    private BlockAlignment _descriptionAlignment = BlockAlignment.Left;
    private BlockAlignment _contactsAlignment = BlockAlignment.Left;
    private BlockAlignment _qrAlignment = BlockAlignment.Center;
    private bool _showDescriptions = true;
    private bool _compactSpacing;
    private bool _authorInMeta;
    private bool _autoCompactSpacing;
    private bool _autoAuthorInMeta;
    private bool _compactSpacingUserSet;
    private bool _authorInMetaUserSet;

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

    /// <summary>Старый общий размер текста (для миграции прежних настроек).</summary>
    public BookletTextSize BookletTextSize
    {
        get => _bookletTextSize;
        set => Set(ref _bookletTextSize, value);
    }

    /// <summary>Размер текста шапки: название театра, месяц, даты.</summary>
    public BookletTextSize HeaderTextSize
    {
        get => _headerTextSize;
        set
        {
            _headerTextSizeSet = true;
            Set(ref _headerTextSize, value);
        }
    }

    /// <summary>Размер текста записей о спектаклях.</summary>
    public BookletTextSize EntryTextSize
    {
        get => _entryTextSize;
        set
        {
            _entryTextSizeSet = true;
            if (!Set(ref _entryTextSize, value))
                return;

            // Для крупных режимов помогаем раскладке, но не трогаем то,
            // что пользователь уже настроил вручную.
            if (value is BookletTextSize.Large or BookletTextSize.Maximum)
            {
                if (!_compactSpacingUserSet)
                {
                    _autoCompactSpacing = true;
                    CompactSpacing = true;
                    _autoCompactSpacing = false;
                }

                if (!_authorInMetaUserSet)
                {
                    _autoAuthorInMeta = true;
                    AuthorInMeta = true;
                    _autoAuthorInMeta = false;
                }
            }
        }
    }

    /// <summary>Выравнивание шапки буклета.</summary>
    public BlockAlignment HeaderAlignment
    {
        get => _headerAlignment;
        set => Set(ref _headerAlignment, value);
    }

    /// <summary>Выравнивание строки даты и дня недели.</summary>
    public BlockAlignment DateAlignment
    {
        get => _dateAlignment;
        set => Set(ref _dateAlignment, value);
    }

    /// <summary>Выравнивание времени показа.</summary>
    public BlockAlignment TimeAlignment
    {
        get => _timeAlignment;
        set => Set(ref _timeAlignment, value);
    }

    /// <summary>Выравнивание сцены / пометки.</summary>
    public BlockAlignment StageAlignment
    {
        get => _stageAlignment;
        set => Set(ref _stageAlignment, value);
    }

    /// <summary>Выравнивание автора.</summary>
    public BlockAlignment AuthorAlignment
    {
        get => _authorAlignment;
        set => Set(ref _authorAlignment, value);
    }

    /// <summary>Выравнивание названия спектакля.</summary>
    public BlockAlignment TitleAlignment
    {
        get => _titleAlignment;
        set => Set(ref _titleAlignment, value);
    }

    /// <summary>Выравнивание строки жанра, возраста и продолжительности.</summary>
    public BlockAlignment MetaAlignment
    {
        get => _metaAlignment;
        set => Set(ref _metaAlignment, value);
    }

    /// <summary>Выравнивание описания спектакля.</summary>
    public BlockAlignment DescriptionAlignment
    {
        get => _descriptionAlignment;
        set => Set(ref _descriptionAlignment, value);
    }

    /// <summary>Выравнивание контактов и QR-кодов.</summary>
    public BlockAlignment ContactsAlignment
    {
        get => _contactsAlignment;
        set => Set(ref _contactsAlignment, value);
    }

    /// <summary>Выравнивание ряда QR-кодов на обороте.</summary>
    public BlockAlignment QrAlignment
    {
        get => _qrAlignment;
        set => Set(ref _qrAlignment, value);
    }

    /// <summary>Печатать описания спектаклей в буклете.</summary>
    public bool ShowDescriptions
    {
        get => _showDescriptions;
        set => Set(ref _showDescriptions, value);
    }

    /// <summary>Более плотные отступы — освобождают место для крупного текста.</summary>
    public bool CompactSpacing
    {
        get => _compactSpacing;
        set
        {
            if (!_autoCompactSpacing)
                _compactSpacingUserSet = true;
            Set(ref _compactSpacing, value);
        }
    }

    /// <summary>Печатать автора в одной строке с жанром и продолжительностью.</summary>
    public bool AuthorInMeta
    {
        get => _authorInMeta;
        set
        {
            if (!_autoAuthorInMeta)
                _authorInMetaUserSet = true;
            Set(ref _authorInMeta, value);
        }
    }

    /// <summary>Верхний предел масштаба текста шапки.</summary>
    [JsonIgnore]
    public double HeaderTextScale => HeaderScaleFor(HeaderTextSize);

    /// <summary>Верхний предел масштаба текста записей.</summary>
    [JsonIgnore]
    public double EntryTextScale => ScaleFor(EntryTextSize);

    private static double ScaleFor(BookletTextSize size) => size switch
    {
        BookletTextSize.Compact => 1.05,
        BookletTextSize.Large => 1.40,
        BookletTextSize.Maximum => 1.60,
        _ => 1.20
    };

    // Шапка и так крупнее записей, поэтому её шкала мягче.
    private static double HeaderScaleFor(BookletTextSize size) => size switch
    {
        BookletTextSize.Compact => 0.90,
        BookletTextSize.Large => 1.20,
        BookletTextSize.Maximum => 1.40,
        _ => 1.05
    };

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

    /// <summary>Переносит прежнюю общую настройку в раздельные размеры шапки и записей.</summary>
    private void MigrateTextSizes()
    {
        if (_headerTextSizeSet || _entryTextSizeSet)
            return;

        HeaderTextSize = BookletTextSize;
        EntryTextSize = BookletTextSize;
    }

    /// <summary>Приводит настройки в согласованный вид (после чтения из файла).</summary>
    public void Normalize()
    {
        MigrateTextSizes();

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
