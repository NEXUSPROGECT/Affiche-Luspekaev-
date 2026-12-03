using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Afisha.Models;
using Afisha.Services;

namespace Afisha.ViewModels;

/// <summary>Логика окна: данные афиши, автосохранение, предпросмотр и команды.</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly StorageService _storage = new();
    private readonly TemplateService _templates = new();
    private readonly PosterRenderer _renderer;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _previewTimer;
    private readonly HashSet<INotifyPropertyChanged> _trackedItems = new();
    private readonly HashSet<INotifyCollectionChanged> _trackedCollections = new();

    private PosterDocument _document = new();
    private AppSettings _settings = new();
    private Performance? _selectedPerformance;
    private string? _currentPath;
    private string _statusText = "";
    private string _saveInfo = "";
    private string _templateError = "";
    private bool _suppressChanges;
    private bool _initialized;
    private bool _applyingEffectiveSize;
    private bool _effectiveSizeApplied;

    public MainViewModel()
    {
        _renderer = new PosterRenderer(_templates);

        _saveTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveNow();
        };

        _previewTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(180)
        };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            RenderPreview();
        };

        AddSlotCommand = new RelayCommand<DayPoster>(AddSlot);
        RemoveSlotCommand = new RelayCommand<DayPoster>(RemoveSlot);
        DeleteSlotCommand = new RelayCommand<Slot>(DeleteSlot);
        GenerateDaysCommand = new RelayCommand(GenerateDays);
        NewPosterCommand = new RelayCommand(NewPoster);
        DemoDataCommand = new RelayCommand(LoadDemoData);
        OpenPosterCommand = new RelayCommand(OpenPoster);
        SaveAsCommand = new RelayCommand(SaveAs);
        ExportPdfCommand = new RelayCommand(() => RequestExportPdf?.Invoke());
        RefreshPreviewCommand = new RelayCommand(() =>
        {
            StatusText = "";
            RenderPreview();
        });
        AddPerformanceCommand = new RelayCommand(AddPerformance);
        RemovePerformanceCommand = new RelayCommand<Performance>(RemovePerformance);
        OpenTemplateFolderCommand = new RelayCommand(() => OpenFolder(AppPaths.TemplateDir));
        OpenDataFolderCommand = new RelayCommand(() => OpenFolder(AppPaths.DataRoot));
        OpenTemplateReadmeCommand = new RelayCommand(() => OpenFile(_templates.ReadmePath));
        RestoreTemplateCommand = new RelayCommand(RestoreTemplate);
    }

    // --- События и внешние обработчики (подключаются из окна) ---

    /// <summary>Нужно обновить WebView2: передаётся URL страницы предпросмотра.</summary>
    public event Action<string>? PreviewRequested;

    public Func<string?, string?>? RequestSavePath { get; set; }
    public Func<string?, string?>? RequestOpenPath { get; set; }
    public Func<string, string, bool>? Confirm { get; set; }
    public Action<string, string>? Notify { get; set; }
    public Action? RequestExportPdf { get; set; }

    // --- Данные ---

    public PosterDocument Document
    {
        get => _document;
        private set
        {
            _document = value;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(CurrentFileName));
        }
    }

    public AppSettings Settings => _settings;

    /// <summary>Спектакль, выбранный в справочнике (для панели редактирования).</summary>
    public Performance? SelectedPerformance
    {
        get => _selectedPerformance;
        set
        {
            if (Set(ref _selectedPerformance, value))
                RaisePropertyChanged(nameof(HasSelectedPerformance));
        }
    }

    public bool HasSelectedPerformance => _selectedPerformance is not null;

    public string? CurrentPath
    {
        get => _currentPath;
        private set
        {
            _currentPath = value;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(CurrentFileName));
        }
    }

    public string CurrentFileName
        => string.IsNullOrEmpty(CurrentPath) ? "файл ещё не сохранён" : Path.GetFileName(CurrentPath);

    public string StatusText
    {
        get => _statusText;
        private set => Set(ref _statusText, value);
    }

    public string SaveInfo
    {
        get => _saveInfo;
        private set => Set(ref _saveInfo, value);
    }

    public string TemplateError
    {
        get => _templateError;
        private set
        {
            if (Set(ref _templateError, value))
                RaisePropertyChanged(nameof(HasTemplateError));
        }
    }

    public bool HasTemplateError => !string.IsNullOrEmpty(TemplateError);

    public IReadOnlyList<int> SlotCountOptions { get; } = new[] { 0, 1, 2, 3, 4, 5, 6 };

    public IReadOnlyList<LayoutOption> LayoutOptions { get; } = new[]
    {
        new LayoutOption(PosterLayout.BookletA5, "Буклет: 2 колонки на A4, 2 стороны"),
        new LayoutOption(PosterLayout.CalendarA4, "A4: календарь одной страницей")
    };

    public IReadOnlyList<OrientationOption> OrientationOptions { get; } = new[]
    {
        new OrientationOption(BookletOrientation.Portrait, "Книжная: две узкие колонки (как на фото)"),
        new OrientationOption(BookletOrientation.Landscape, "Альбомная: две A5 рядом")
    };

    public IReadOnlyList<BookletTextSizeOption> BookletTextSizeOptions { get; } = new[]
    {
        new BookletTextSizeOption(BookletTextSize.Compact, "Компактный"),
        new BookletTextSizeOption(BookletTextSize.Normal, "Обычный"),
        new BookletTextSizeOption(BookletTextSize.Large, "Крупный"),
        new BookletTextSizeOption(BookletTextSize.Maximum, "Максимальный")
    };

    public IReadOnlyList<AlignmentOption> AlignmentOptions { get; } = new[]
    {
        new AlignmentOption(BlockAlignment.Left, "Слева"),
        new AlignmentOption(BlockAlignment.Center, "По центру"),
        new AlignmentOption(BlockAlignment.Right, "Справа")
    };

    // --- Команды ---

    public RelayCommand<DayPoster> AddSlotCommand { get; }
    public RelayCommand<DayPoster> RemoveSlotCommand { get; }
    public RelayCommand<Slot> DeleteSlotCommand { get; }
    public RelayCommand GenerateDaysCommand { get; }
    public RelayCommand NewPosterCommand { get; }
    public RelayCommand DemoDataCommand { get; }
    public RelayCommand OpenPosterCommand { get; }
    public RelayCommand SaveAsCommand { get; }
    public RelayCommand ExportPdfCommand { get; }
    public RelayCommand RefreshPreviewCommand { get; }
    public RelayCommand AddPerformanceCommand { get; }
    public RelayCommand<Performance> RemovePerformanceCommand { get; }
    public RelayCommand OpenTemplateFolderCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand OpenTemplateReadmeCommand { get; }
    public RelayCommand RestoreTemplateCommand { get; }

    // --- Запуск ---

    public void Initialize()
    {
        AppPaths.EnsureCreated();

        HangSettings(_storage.LoadSettings());

        try
        {
            _templates.Initialize();
            _templates.Changed += OnTemplateFilesChanged;
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Не удалось обновить файлы шаблона",
                "Программа сможет работать со старым шаблоном, но новые возможности могут быть недоступны.\n\n" +
                ex.Message + "\n\nПопробуйте нажать «Сбросить шаблон» в настройках.");
        }

        PosterDocument document;
        var lastPath = _settings.LastFilePath;

        if (!string.IsNullOrWhiteSpace(lastPath) && File.Exists(lastPath))
        {
            try
            {
                document = _storage.LoadDocument(lastPath);
                CurrentPath = lastPath;
            }
            catch (Exception ex)
            {
                Notify?.Invoke("Не удалось открыть прошлую афишу",
                    $"Файл {lastPath} не удалось прочитать.\n\n{ex.Message}\n\nБудет создана новая афиша.");
                document = CreateDefaultDocument();
                CurrentPath = AppPaths.DefaultPosterFile;
            }
        }
        else
        {
            document = CreateDefaultDocument();
            CurrentPath = AppPaths.DefaultPosterFile;
        }

        AttachDocument(document);
        _initialized = true;

        // При запуске не понижаем сохранённый размер автоматически:
        // список обновится, когда пользователь сам выберет новый размер.
        _effectiveSizeApplied = true;

        SaveNow();
        RenderPreview();
    }

    public void Shutdown()
    {
        if (!_initialized)
            return;

        _saveTimer.Stop();
        _previewTimer.Stop();
        SaveNow();
        UnhookSettings();
        _templates.Changed -= OnTemplateFilesChanged;
        _templates.Dispose();
    }

    // --- Генерация сетки ---

    private PosterDocument CreateDefaultDocument(DateTime? month = null)
    {
        var today = month ?? DateTime.Today;
        var document = new PosterDocument
        {
            Title = "Афиша",
            DateFrom = new DateTime(today.Year, today.Month, 1),
            DateTo = new DateTime(today.Year, today.Month, 1).AddMonths(1).AddDays(-1)
        };

        BuildDays(document, document.DateFrom, document.DateTo, keepExisting: false);
        return document;
    }

    private void GenerateDays()
    {
        var from = Document.DateFrom.Date;
        var to = Document.DateTo.Date;

        if (to < from)
        {
            StatusText = "Дата окончания раньше даты начала.";
            return;
        }

        var removedFilled = Document.Days
            .Where(d => d.Date.Date < from || d.Date.Date > to)
            .Count(d => d.Slots.Any(s => s.HasPerformance));

        if (removedFilled > 0 &&
            Confirm?.Invoke("Изменить период?",
                $"За пределами нового периода {removedFilled} дн. с заполненными спектаклями. Они будут удалены из афиши.") != true)
        {
            return;
        }

        BuildDays(Document, from, to, keepExisting: true);
        RefreshSlotTimes();
        StatusText = $"Сетка обновлена: {Document.Days.Count} дн.";
        MarkDirty();
    }

    private void BuildDays(PosterDocument document, DateTime from, DateTime to, bool keepExisting)
    {
        var existing = keepExisting
            ? document.Days
                .Where(d => d.Date.Date >= from && d.Date.Date <= to)
                .GroupBy(d => d.Date.Date)
                .ToDictionary(g => g.Key, g => g.First())
            : new Dictionary<DateTime, DayPoster>();

        var days = new List<DayPoster>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (existing.TryGetValue(date, out var day))
            {
                days.Add(day);
            }
            else
            {
                day = new DayPoster { Date = date };
                AddDefaultSlots(day);
                days.Add(day);
            }
        }

        _suppressChanges = true;
        try
        {
            document.Days.Clear();
            foreach (var day in days)
                document.Days.Add(day);
        }
        finally
        {
            _suppressChanges = false;
        }
    }

    private void AddDefaultSlots(DayPoster day)
    {
        var count = Settings.DefaultSlotsFor(day.Date.DayOfWeek);
        for (var i = 0; i < count; i++)
            day.Slots.Add(new Slot());
    }

    private void AddSlot(DayPoster? day)
    {
        if (day is null)
            return;

        day.Slots.Add(new Slot());
        RefreshSlotTimes();
        MarkDirty();
    }

    private void RemoveSlot(DayPoster? day)
    {
        if (day is null || day.Slots.Count == 0)
            return;

        if (day.Slots[^1].HasPerformance &&
            Confirm?.Invoke("Удалить постановку?",
                $"В дне {day.DisplayDate} будет удалена последняя постановка.") != true)
        {
            return;
        }

        day.Slots.RemoveAt(day.Slots.Count - 1);
        RefreshSlotTimes();
        MarkDirty();
    }

    private void DeleteSlot(Slot? slot)
    {
        if (slot is null)
            return;

        var day = Document.Days.FirstOrDefault(d => d.Slots.Contains(slot));
        if (day is null)
            return;

        if (slot.HasPerformance &&
            Confirm?.Invoke("Удалить постановку?",
                $"«{slot.PerformanceName}» будет убрана из дня {day.DisplayDate}.") != true)
        {
            return;
        }

        day.Slots.Remove(slot);
        RefreshSlotTimes();
        MarkDirty();
    }

    // --- Справочник ---

    private void AddPerformance()
    {
        var performance = new Performance { Name = "" };
        Document.Performances.Insert(0, performance);
        SelectedPerformance = performance;
        MarkDirty();
    }

    private void RemovePerformance(Performance? performance)
    {
        if (performance is null)
            return;

        var used = Document.Days.Sum(d => d.Slots.Count(s => ReferenceEquals(s.Performance, performance)));
        if (used > 0 &&
            Confirm?.Invoke("Удалить спектакль?",
                $"«{performance.Name}» встречается в афише {used} раз(а). Все эти слоты станут пустыми.") != true)
        {
            return;
        }

        foreach (var slot in Document.Days.SelectMany(d => d.Slots))
        {
            if (ReferenceEquals(slot.Performance, performance) || slot.PerformanceId == performance.Id)
                slot.ClearPerformance();
        }

        Document.Performances.Remove(performance);
        if (ReferenceEquals(SelectedPerformance, performance))
            SelectedPerformance = null;

        MarkDirty();
    }

    // --- Файлы ---

    private void NewPoster()
    {
        var document = CreateDefaultDocument();

        // Справочник переходит в новую афишу, чтобы не заполнять его заново каждый месяц.
        foreach (var performance in Document.Performances)
        {
            document.Performances.Add(new Performance
            {
                Name = performance.Name,
                Author = performance.Author,
                Genre = performance.Genre,
                Duration = performance.Duration,
                Description = performance.Description,
                Stage = performance.Stage,
                IsPremiere = performance.IsPremiere
            });
        }

        var suggestedPath = AppPaths.SuggestPosterFileName(document.DateFrom);

        if (File.Exists(suggestedPath))
        {
            var openExisting = Confirm?.Invoke("Афиша на этот месяц уже есть",
                $"Файл «{Path.GetFileName(suggestedPath)}» уже существует.\n\n" +
                "Да — открыть существующую афишу.\n" +
                "Нет — создать новую и заменить файл этого месяца.");

            if (openExisting == true)
            {
                OpenDocument(suggestedPath);
                return;
            }
        }

        CurrentPath = suggestedPath;
        AttachDocument(document);
        SaveNow();
        RenderPreview();
        StatusText = "Создана новая афиша.";
    }

    private void OpenPoster()
    {
        var path = RequestOpenPath?.Invoke(CurrentPath);
        if (string.IsNullOrWhiteSpace(path))
            return;

        OpenDocument(path);
    }

    private void OpenDocument(string path)
    {
        try
        {
            var document = _storage.LoadDocument(path);
            CurrentPath = path;
            AttachDocument(document);
            _settings.LastFilePath = path;
            SaveNow();
            RenderPreview();
            StatusText = $"Открыто: {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Не удалось открыть файл", $"{path}\n\n{ex.Message}");
        }
    }

    public void SaveAs()
    {
        var path = RequestSavePath?.Invoke(CurrentPath);
        if (string.IsNullOrWhiteSpace(path))
            return;

        CurrentPath = path;
        SaveNow();
        RenderPreview();
        StatusText = $"Сохранено как {Path.GetFileName(path)}";
    }

    public void SaveNow()
    {
        if (!_initialized || string.IsNullOrEmpty(CurrentPath))
            return;

        try
        {
            _storage.SaveDocument(CurrentPath, Document);
            _settings.LastFilePath = CurrentPath;
            _storage.SaveSettings(Settings);
            SaveInfo = $"Сохранено в {DateTime.Now:HH:mm}";
        }
        catch (Exception ex)
        {
            StatusText = $"Не удалось сохранить: {ex.Message}";
        }
    }

    // --- Предпросмотр ---

    /// <summary>Пересобирает HTML и возвращает URL. Бросает исключение, если шаблон сломан.</summary>
    public string ForceRender()
    {
        try
        {
            _renderer.Render(Document, Settings);
            TemplateError = "";
        }
        catch (Exception ex)
        {
            TemplateError = ex.Message;
            _renderer.WriteError(ex.Message);
            PreviewRequested?.Invoke(AppPaths.PreviewUrl);
            throw new InvalidOperationException(
                "В шаблоне есть ошибка, поэтому PDF не создан.\n\n" + ex.Message, ex);
        }

        var url = AppPaths.PreviewUrl;
        PreviewRequested?.Invoke(url);
        return url;
    }

    private void RenderPreview()
    {
        try
        {
            _renderer.Render(Document, Settings);
            TemplateError = "";
            if (StatusText.StartsWith("Ошибка шаблона", StringComparison.Ordinal))
                StatusText = "";
        }
        catch (Exception ex)
        {
            TemplateError = ex.Message;
            StatusText = "Ошибка шаблона — подробности в предпросмотре.";
            _renderer.WriteError(ex.Message);
        }

        PreviewRequested?.Invoke(AppPaths.PreviewUrl);
    }

    private void OnTemplateFilesChanged()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
            return;

        dispatcher.BeginInvoke(() =>
        {
            if (!_initialized)
                return;

            StatusText = "Шаблон обновлён.";
            RenderPreview();
        });
    }

    private void RestoreTemplate()
    {
        if (Confirm?.Invoke("Восстановить шаблон?",
                "Файлы poster.html и poster.css будут заменены исходными. " +
                "Если вы их меняли, изменения пропадут.") != true)
        {
            return;
        }

        try
        {
            _templates.RestoreDefaults();
            RenderPreview();
            StatusText = "Шаблон восстановлен по умолчанию.";
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Не удалось восстановить шаблон", ex.Message);
        }
    }

    // --- Автосохранение и слежение за изменениями ---

    private void MarkDirty()
    {
        if (_suppressChanges || !_initialized)
            return;

        _saveTimer.Stop();
        _saveTimer.Start();
        _previewTimer.Stop();
        _previewTimer.Start();
        SaveInfo = "Сохранение…";
    }

    /// <summary>Проставляет времена слотов из настроек дней недели.</summary>
    private void RefreshSlotTimes()
    {
        foreach (var day in Document.Days)
        {
            for (var i = 0; i < day.Slots.Count; i++)
                day.Slots[i].DefaultTime = Settings.TimeFor(day.Date.DayOfWeek, i);
        }
    }

    private void OnTrackedItemChanged(object? sender, PropertyChangedEventArgs e) => MarkDirty();

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (var item in e.NewItems)
                TrackItem(item);

        if (e.OldItems is not null)
            foreach (var item in e.OldItems)
                UntrackItem(item);

        MarkDirty();
    }

    private void AttachDocument(PosterDocument document)
    {
        if (_document is not null)
            _document.PropertyChanged -= OnTrackedItemChanged;

        UntrackAll();

        _document = document;
        _document.PropertyChanged += OnTrackedItemChanged;

        TrackCollection(_document.Performances);
        TrackCollection(_document.Days);

        foreach (var performance in _document.Performances)
            TrackItem(performance);

        foreach (var day in _document.Days)
            TrackItem(day);

        SelectedPerformance = null;
        RefreshSlotTimes();

        RaisePropertyChanged(nameof(Document));
        RaisePropertyChanged(nameof(CurrentFileName));
    }

    private void TrackItem(object? item)
    {
        switch (item)
        {
            case DayPoster day:
                TrackCollection(day.Slots);
                foreach (var slot in day.Slots)
                    TrackItem(slot);
                break;
        }

        if (item is INotifyPropertyChanged notify && _trackedItems.Add(notify))
            notify.PropertyChanged += OnTrackedItemChanged;
    }

    private void UntrackItem(object? item)
    {
        switch (item)
        {
            case DayPoster day:
                UntrackCollection(day.Slots);
                foreach (var slot in day.Slots)
                    UntrackItem(slot);
                break;
        }

        if (item is INotifyPropertyChanged notify && _trackedItems.Remove(notify))
            notify.PropertyChanged -= OnTrackedItemChanged;
    }

    private void TrackCollection(INotifyCollectionChanged collection)
    {
        if (_trackedCollections.Add(collection))
            collection.CollectionChanged += OnCollectionChanged;
    }

    private void UntrackCollection(INotifyCollectionChanged collection)
    {
        if (_trackedCollections.Remove(collection))
            collection.CollectionChanged -= OnCollectionChanged;
    }

    private void UntrackAll()
    {
        foreach (var collection in _trackedCollections.ToList())
            collection.CollectionChanged -= OnCollectionChanged;

        _trackedCollections.Clear();

        foreach (var item in _trackedItems.ToList())
            item.PropertyChanged -= OnTrackedItemChanged;

        _trackedItems.Clear();
    }

    private void HangSettings(AppSettings settings)
    {
        UnhookSettings();

        _settings = settings;
        _settings.PropertyChanged += OnSettingsChanged;
        _settings.Weekdays.CollectionChanged += OnWeekdaysChanged;

        foreach (var weekday in _settings.Weekdays)
            HookWeekday(weekday);

        RaisePropertyChanged(nameof(Settings));
    }

    private void UnhookSettings()
    {
        if (_settings is null)
            return;

        _settings.PropertyChanged -= OnSettingsChanged;
        _settings.Weekdays.CollectionChanged -= OnWeekdaysChanged;

        foreach (var weekday in _settings.Weekdays)
            UnhookWeekday(weekday);
    }

    private void HookWeekday(WeekdaySetting weekday)
    {
        weekday.PropertyChanged += OnSettingsChanged;
        weekday.Times.CollectionChanged += OnWeekdayTimesChanged;

        foreach (var time in weekday.Times)
            time.PropertyChanged += OnSettingsChanged;
    }

    private void UnhookWeekday(WeekdaySetting weekday)
    {
        weekday.PropertyChanged -= OnSettingsChanged;
        weekday.Times.CollectionChanged -= OnWeekdayTimesChanged;

        foreach (var time in weekday.Times)
            time.PropertyChanged -= OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.EntryTextSize) && !_applyingEffectiveSize)
            _effectiveSizeApplied = false;

        RefreshSlotTimes();
        MarkDirty();
    }

    /// <summary>
    /// Если автоподбор не смог выдержать выбранный размер записей,
    /// показываем в списке на один шаг меньше — как фактически получилось.
    /// </summary>
    public void ApplyEffectiveEntryTextSize(double actualScale)
    {
        if (!_initialized || _suppressChanges || _applyingEffectiveSize || _effectiveSizeApplied)
            return;

        // Отражаем откат только для крупных режимов: «Обычный» и так близок к факту.
        if (_settings.EntryTextSize is not (BookletTextSize.Large or BookletTextSize.Maximum))
            return;

        var cap = _settings.EntryTextScale;
        if (actualScale >= cap - 0.04)
            return;

        var lower = NextLowerEntrySize(_settings.EntryTextSize);
        if (lower is not null)
        {
            _applyingEffectiveSize = true;
            try
            {
                _settings.EntryTextSize = lower.Value;
            }
            finally
            {
                _applyingEffectiveSize = false;
            }
        }

        _effectiveSizeApplied = true;
    }

    private static BookletTextSize? NextLowerEntrySize(BookletTextSize size) => size switch
    {
        BookletTextSize.Maximum => BookletTextSize.Large,
        BookletTextSize.Large => BookletTextSize.Normal,
        BookletTextSize.Normal => BookletTextSize.Compact,
        _ => null
    };

    private void OnWeekdaysChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (WeekdaySetting weekday in e.NewItems)
                HookWeekday(weekday);

        if (e.OldItems is not null)
            foreach (WeekdaySetting weekday in e.OldItems)
                UnhookWeekday(weekday);

        RefreshSlotTimes();
        MarkDirty();
    }

    private void OnWeekdayTimesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (WeekdayTime time in e.NewItems)
                time.PropertyChanged += OnSettingsChanged;

        if (e.OldItems is not null)
            foreach (WeekdayTime time in e.OldItems)
                time.PropertyChanged -= OnSettingsChanged;

        RefreshSlotTimes();
        MarkDirty();
    }

    // --- Системные действия ---

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch
        {
            // Папку открыть не удалось — не критично.
        }
    }

    private static void OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;

            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
            }
            catch
            {
                // ignore
            }
        }
    }

    // --- Демонстрационные данные ---

    private void ApplyDemoSettings()
    {
        _settings.TheatreName = "Театр имени П. Б. Луспекаева";
        _settings.TheatreFullName = "ГБУК ЛНР «ЛУГАНСКИЙ РЕСПУБЛИКАНСКИЙ АКАДЕМИЧЕСКИЙ РУССКИЙ ДРАМАТИЧЕСКИЙ ТЕАТР ИМЕНИ П.Б. ЛУСПЕКАЕВА»";
        _settings.MinistryLine = "Министерство культуры Луганской Народной Республики";
        _settings.AdminPhones = "+7 (900) 123-45-67\n+7 (900) 234-56-78\n+7 (900) 345-67-89";
        _settings.BoxOfficePhones = "50-00-00\n+7 (900) 456-78-90";
        _settings.Website = "https://teatr-example.ru";
        _settings.TicketsUrl = "tickets.example.ru";
        _settings.MaxUrl = "https://max.ru/example";
        _settings.VkUrl = "https://vk.com/example";
        _settings.QrForTickets = true;
        _settings.QrForWebsite = true;
        _settings.QrForVk = true;
        _settings.QrForMax = true;
        _settings.QrForCustom = false;
        _settings.QrCustomCaption = "";
        _settings.FooterNote = "Билеты в кассе и на сайте театра";
    }

    /// <summary>Если пользователь ещё ничего не заполнял, даём демо-шапку и контакты.</summary>
    private void EnsureDemoSettingsIfEmpty()
    {
        if (string.IsNullOrWhiteSpace(_settings.TheatreFullName) &&
            string.IsNullOrWhiteSpace(_settings.TheatreName))
        {
            _settings.TheatreFullName = "ГБУК ЛНР «ЛУГАНСКИЙ РЕСПУБЛИКАНСКИЙ АКАДЕМИЧЕСКИЙ РУССКИЙ ДРАМАТИЧЕСКИЙ ТЕАТР ИМЕНИ П.Б. ЛУСПЕКАЕВА»";
            _settings.MinistryLine = "Министерство культуры Луганской Народной Республики";
        }

        var contactsEmpty =
            string.IsNullOrWhiteSpace(_settings.AdminPhones) &&
            string.IsNullOrWhiteSpace(_settings.BoxOfficePhones) &&
            string.IsNullOrWhiteSpace(_settings.Website) &&
            string.IsNullOrWhiteSpace(_settings.TicketsUrl) &&
            string.IsNullOrWhiteSpace(_settings.VkUrl) &&
            string.IsNullOrWhiteSpace(_settings.MaxUrl);

        if (contactsEmpty)
        {
            _settings.AdminPhones = "+7 (900) 123-45-67\n+7 (900) 234-56-78";
            _settings.BoxOfficePhones = "50-00-00";
            _settings.Website = "https://teatr-example.ru";
            _settings.TicketsUrl = "tickets.example.ru";
            _settings.VkUrl = "https://vk.com/example";
            _settings.MaxUrl = "https://max.ru/example";
        }
    }

    private void LoadDemoData()
    {
        if (!_initialized)
            return;

        if (Document.Performances.Count > 0 &&
            Confirm?.Invoke("Демонстрационные данные",
                "Текущая афиша будет заменена примером с тестовыми спектаклями.\n" +
                "Ваш файл афиши уже сохранён; его можно снова открыть через «Открыть».\n\nПродолжить?") != true)
        {
            return;
        }

        SaveNow();

        Settings.LayoutMode = PosterLayout.BookletA5;
        Settings.SheetOrientation = BookletOrientation.Portrait;

        LoadSampleData(applyDemoSettings: false);
        StatusText = "Загружен демонстрационный пример. Его можно править как обычную афишу.";
    }

    /// <summary>Заполняет афишу демонстрационными данными.</summary>
    public void LoadSampleData(DateTime? month = null, bool applyDemoSettings = true)
    {
        var document = CreateDefaultDocument(month);
        document.Title = "Афиша";

        if (applyDemoSettings)
            ApplyDemoSettings();
        else
            EnsureDemoSettingsIfEmpty();

        var samples = new (string Name, string Author, string Genre, string Age, string Duration, string Description, string Stage, bool Premiere, bool Intermission)[]
        {
            ("Щелкунчик", "П. И. Чайковский", "балет", "6+", "2 ч 20 мин",
                "Рождественская сказка о девочке Мари, Щелкунчике и Мышином короле.", "", false, true),
            ("Лебединое озеро", "П. И. Чайковский", "балет", "12+", "2 ч 40 мин",
                "История принцессы Одетты и принца Зигфрида, разрушающая чары злого колдуна.", "", false, true),
            ("Ревизор", "Н. В. Гоголь", "комедия", "12+", "2 ч 30 мин",
                "Уездный город принимает мелкого чиновника за столичного ревизора.", "Основная сцена", false, false),
            ("Три сестры", "А. П. Чехов", "драма", "16+", "2 ч 50 мин",
                "Три сестры мечтают вернуться в Москву, пока жизнь проходит мимо.", "", false, true),
            ("Мастер и Маргарита",
                "М. А. Булгаков по мотивам романа «Мастер и Маргарита»",
                "мистическая драма", "16+", "3 ч",
                "Воланд приходит в Москву, а Маргарита спасает своего Мастера.",
                "Театр на сцене", false, true),
            ("Гамлет", "У. Шекспир", "трагедия", "16+", "2 ч 45 мин",
                "Принц датский ищет правду о смерти отца и цену мести.", "", false, false),
            ("Вишнёвый сад", "А. П. Чехов", "комедия", "12+", "2 ч 30 мин",
                "Семья Раневских прощается с домом и садом, с прошлым и собой.", "", false, false),
            ("Пиковая дама", "А. С. Пушкин", "драма", "12+", "2 ч 20 мин",
                "Германн одержим тайной трёх карт старой графини.", "Малая сцена", false, false),
            ("Снежная королева", "Е. Л. Шварц", "сказка", "0+", "1 ч 10 мин",
                "Кай и Герда в царстве льда: о дружбе, верности и тепле.",
                "Театр на сцене", true, false)
        };

        foreach (var (name, author, genre, age, duration, description, stage, premiere, intermission) in samples)
        {
            document.Performances.Add(new Performance
            {
                Name = name,
                Author = author,
                Genre = genre,
                Age = age,
                Duration = duration,
                Description = description,
                Stage = stage,
                IsPremiere = premiere,
                HasIntermission = intermission
            });
        }

        var schedule = new (int Day, int Slot, string Name, string Time)[]
        {
            (1, 0, "Щелкунчик", "19:00"),
            (3, 0, "Ревизор", "19:00"),
            (5, 0, "Лебединое озеро", "18:00"),
            (6, 0, "Снежная королева", "12:00"),
            (6, 1, "Вишнёвый сад", "18:00"),
            (8, 0, "Щелкунчик", "19:00"),
            (10, 0, "Пиковая дама", "19:00"),
            (12, 0, "Мастер и Маргарита", "18:00"),
            (13, 0, "Гамлет", "12:00"),
            (13, 1, "Вишнёвый сад", "18:00"),
            (15, 0, "Щелкунчик", "19:00"),
            (17, 0, "Три сестры", "19:00"),
            (19, 0, "Лебединое озеро", "18:00"),
            (20, 0, "Гамлет", "12:00"),
            (20, 1, "Пиковая дама", "18:00"),
            (24, 0, "Ревизор", "19:00"),
            (26, 0, "Мастер и Маргарита", "18:00"),
            (27, 0, "Вишнёвый сад", "12:00"),
            (29, 0, "Щелкунчик", "19:00"),
            (31, 0, "Лебединое озеро", "18:00")
        };

        foreach (var (dayNumber, slotIndex, name, time) in schedule)
        {
            var day = document.Days.FirstOrDefault(d => d.Date.Day == dayNumber);
            if (day is null)
                continue;

            while (day.Slots.Count <= slotIndex)
                day.Slots.Add(new Slot());

            var performance = document.Performances.First(p => p.Name == name);
            var slot = day.Slots[slotIndex];
            slot.Performance = performance;

            if (!string.IsNullOrWhiteSpace(time))
                slot.TimeOverride = time;
        }

        CurrentPath = Path.Combine(AppPaths.DataRoot, "Пример.json");
        AttachDocument(document);
        _initialized = true;
        SaveNow();
        RenderPreview();
    }
}

public sealed record LayoutOption(PosterLayout Value, string Name)
{
    public override string ToString() => Name;
}

public sealed record OrientationOption(BookletOrientation Value, string Name)
{
    public override string ToString() => Name;
}

public sealed record BookletTextSizeOption(BookletTextSize Value, string Name)
{
    public override string ToString() => Name;
}

public sealed record AlignmentOption(BlockAlignment Value, string Name)
{
    public override string ToString() => Name;
}
