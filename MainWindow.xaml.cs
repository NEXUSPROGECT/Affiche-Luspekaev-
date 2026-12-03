using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afisha.Models;
using Afisha.Services;
using Afisha.ViewModels;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace Afisha;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private bool _webViewReady;
    private string? _pendingPreviewUrl;
    private string? _expectedNavigationUrl;
    private TaskCompletionSource<bool>? _navigationCompletion;
    private bool _fitZoom = true;
    private double _zoom = 1;
    private bool _isBusy;
    private bool _updateInProgress;
    private string _lastPrintInfo = "";
    private string _lastMeasureInfo = "";

    public MainWindow()
    {
        InitializeComponent();

        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, area.Width - 24));
        Height = Math.Min(Height, Math.Max(MinHeight, area.Height - 24));

        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.PreviewRequested += OnPreviewRequested;
        _vm.RequestSavePath = AskSavePath;
        _vm.RequestOpenPath = AskOpenPath;
        _vm.Confirm = (title, text) =>
            MessageBox.Show(this, text, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        _vm.Notify = (title, text) =>
            MessageBox.Show(this, text, title, MessageBoxButton.OK, MessageBoxImage.Information);
        _vm.RequestExportPdf = () => _ = ExportPdfAsync();

        if (AppPaths.IsSelfTest)
        {
            // В автотесте никакие диалоги не должны останавливать выполнение.
            _vm.Confirm = (_, _) => true;
            _vm.Notify = (_, _) => { };
        }

        PreviewHost.SizeChanged += (_, _) => ApplyFitZoom();

        VersionText.Text = $"Версия программы: {UpdateService.CurrentVersionText}";

        _vm.Initialize();
        _vm.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppSettings.PageWidthMm) or nameof(AppSettings.LayoutMode)
                or nameof(AppSettings.SheetOrientation))
                Dispatcher.BeginInvoke(ApplyFitZoom);
        };
    }

    // ---------------- WebView2 ----------------

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var ready = await InitializeWebViewAsync();

        if (ready)
            ApplyFitZoom();

        if (AppPaths.UiShotDir is not null)
        {
            await RunUiShotAsync(AppPaths.UiShotDir);
            return;
        }

        if (AppPaths.IsSelfTest)
        {
            if (!ready)
            {
                WriteSelfTestFailure("WebView2 не запустился.");
                Application.Current.Shutdown(1);
                return;
            }

            await RunSelfTestAsync();
        }
    }

    private async Task<bool> InitializeWebViewAsync()
    {
        try
        {
            Preview.DefaultBackgroundColor = System.Drawing.Color.FromArgb(233, 227, 215);

            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Afisha", "WebView2");

            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await Preview.EnsureCoreWebView2Async(environment);

            var core = Preview.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;

            core.SetVirtualHostNameToFolderMapping(
                "afisha.local", AppPaths.TemplateDir, CoreWebView2HostResourceAccessKind.Allow);

            core.NavigationCompleted += OnNavigationCompleted;
            core.WebMessageReceived += OnWebMessageReceived;
            core.NewWindowRequested += (_, args) => args.Handled = true;

            _webViewReady = true;
            SetZoom(1);

            if (!string.IsNullOrEmpty(_pendingPreviewUrl))
            {
                NavigateNow(_pendingPreviewUrl);
                _pendingPreviewUrl = null;
            }

            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Не удалось запустить предпросмотр (компонент Microsoft Edge WebView2).\n\n" +
                "Скорее всего, на компьютере не установлен «Microsoft Edge WebView2 Runtime». " +
                "Его можно бесплатно скачать с сайта Microsoft.\n\n" +
                "Подробности: " + ex.Message,
                "Предпросмотр недоступен", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void OnPreviewRequested(string url)
    {
        if (!_webViewReady)
        {
            _pendingPreviewUrl = url;
            return;
        }

        NavigateNow(url);
    }

    private void NavigateNow(string url)
    {
        if (!_webViewReady)
        {
            _pendingPreviewUrl = url;
            return;
        }

        try
        {
            Preview.CoreWebView2.Navigate(url);
        }
        catch
        {
            // навигация может не успеть, если окно закрывают
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_navigationCompletion is null)
            return;

        if (_expectedNavigationUrl is not null &&
            !string.Equals(Preview.Source?.AbsoluteUri, _expectedNavigationUrl, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _navigationCompletion.TrySetResult(e.IsSuccess);
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Во время экспорта и в автотестах настройки не меняем.
        if (_isBusy || AppPaths.IsSelfTest || AppPaths.UiShotDir is not null)
            return;

        try
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            var root = message.RootElement;

            if (!root.TryGetProperty("type", out var type) || type.GetString() != "afisha-scale")
                return;

            if (root.TryGetProperty("scale", out var scale) && scale.TryGetDouble(out var value))
                _vm.ApplyEffectiveEntryTextSize(value);
        }
        catch
        {
            // Сообщение от страницы не должно ломать программу.
        }
    }

    private async Task<bool> NavigateAndWaitAsync(string url)
    {
        if (!_webViewReady)
            return false;

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _navigationCompletion = completion;
        _expectedNavigationUrl = url;

        try
        {
            Preview.CoreWebView2.Navigate(url);

            var finished = await Task.WhenAny(completion.Task, Task.Delay(TimeSpan.FromSeconds(20)));
            if (finished != completion.Task)
                return false;

            // Дать странице дорисоваться (шрифты, тени, фон).
            await Task.Delay(250);
            return await completion.Task;
        }
        finally
        {
            _navigationCompletion = null;
            _expectedNavigationUrl = null;
        }
    }

    // ---------------- Масштаб ----------------

    private void ApplyFitZoom()
    {
        if (!_fitZoom || !_webViewReady || !IsLoaded)
            return;

        var available = PreviewHost.ActualWidth - 36;
        var pageWidthPx = _vm.Settings.LayoutPageWidthMm / 25.4 * 96;
        if (available <= 50 || pageWidthPx <= 0)
            return;

        SetZoom(Math.Clamp(available / pageWidthPx, 0.25, 1.6));
    }

    private void SetZoom(double zoom)
    {
        _zoom = zoom;

        if (_webViewReady)
        {
            try
            {
                Preview.ZoomFactor = zoom;
            }
            catch
            {
                // контроллер ещё не готов
            }
        }

        ZoomLabel.Text = $"{Math.Round(zoom * 100)}%";
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
    {
        _fitZoom = false;
        SetZoom(Math.Min(1.6, _zoom + 0.1));
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
    {
        _fitZoom = false;
        SetZoom(Math.Max(0.25, _zoom - 0.1));
    }

    private void Fit_Click(object sender, RoutedEventArgs e)
    {
        _fitZoom = true;
        ApplyFitZoom();
    }

    // ---------------- Экспорт PDF ----------------

    private async Task ExportPdfAsync()
    {
        if (_isBusy)
            return;

        if (!_webViewReady)
        {
            MessageBox.Show(this, "Предпросмотр ещё не готов. Подождите пару секунд и попробуйте снова.",
                "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var suggested = AppPaths.SuggestPdfFileName(_vm.Document.DateFrom);
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить афишу в PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = Path.GetFileName(suggested),
            InitialDirectory = Directory.Exists(AppPaths.ExportDir)
                ? AppPaths.ExportDir
                : AppPaths.DataRoot
        };

        if (dialog.ShowDialog(this) != true)
            return;

        _isBusy = true;
        Mouse.OverrideCursor = Cursors.Wait;

        try
        {
            var layout = _vm.Settings.LayoutMode;
            var url = _vm.ForceRender();
            var navigated = await NavigateAndWaitAsync(url);
            if (!navigated)
                throw new InvalidOperationException("Страница предпросмотра не успела загрузиться.");

            if (layout == PosterLayout.BookletA5 && !await WaitForBookletReadyAsync())
                throw new InvalidOperationException(
                    "Не удалось разложить буклет по сторонам. Проверьте файлы booklet.html и booklet.js «Сбросить шаблон».");

            if (layout == PosterLayout.BookletA5 &&
                await ReadDatasetAsync("afishaOverflow") == "1")
            {
                var proceed = MessageBox.Show(this,
                    "Список не помещается на две стороны A5 даже при минимальном шрифте.\n\n" +
                    "PDF можно создать, но часть строк будет обрезана. Продолжить?",
                    "Буклет не помещается", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (proceed != MessageBoxResult.Yes)
                    return;
            }

            var success = await ExportPdfToFileAsync(dialog.FileName);
            if (!success)
                throw new InvalidOperationException("WebView2 не смог создать PDF.");

            var message = layout == PosterLayout.BookletA5
                ? $"PDF сохранён:\n{dialog.FileName}\n\n" +
                  (_vm.Settings.IsPortraitBooklet
                      ? "Печать: A4 книжная, двусторонняя, «переплёт по длинному краю», масштаб 100%.\n" +
                        "После печати разрежьте лист по вертикали на две колонки.\n\n"
                      : "Печать: A4 альбомная, двусторонняя, «переплёт по короткому краю», масштаб 100%.\n" +
                        "После печати разрежьте лист по вертикали.\n\n") +
                  "Открыть файл?"
                : $"PDF сохранён:\n{dialog.FileName}\n\nОткрыть файл?";

            var open = MessageBox.Show(this, message, "Готово",
                MessageBoxButton.YesNo, MessageBoxImage.Information);

            if (open == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось создать PDF",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _isBusy = false;
        }
    }

    private async Task<bool> ExportPdfToFileAsync(string path)
    {
        if (_vm.Settings.LayoutMode == PosterLayout.BookletA5)
            return await ExportBookletPdfAsync(path);

        var core = Preview.CoreWebView2;
        var printSettings = core.Environment.CreatePrintSettings();
        printSettings.ShouldPrintBackgrounds = true;
        printSettings.ShouldPrintHeaderAndFooter = false;
        printSettings.PageWidth = (_vm.Settings.PageWidthMm + 0.4) / 25.4;
        printSettings.MarginTop = 0;
        printSettings.MarginBottom = 0;
        printSettings.MarginLeft = 0;
        printSettings.MarginRight = 0;
        printSettings.Orientation = CoreWebView2PrintOrientation.Portrait;

        double contentHeightPx = 0;

        // Измеряем высоту так, как страница будет выглядеть при печати.
        try
        {
            await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", "{\"media\":\"print\"}");
            await Task.Delay(200);
            contentHeightPx = await MeasureContentHeightAsync();
        }
        catch
        {
            contentHeightPx = await MeasureContentHeightAsync();
        }
        finally
        {
            try
            {
                await core.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", "{\"media\":\"\"}");
            }
            catch
            {
                // ignore
            }
        }

        if (contentHeightPx <= 0)
            contentHeightPx = 1123;

        // A4 по ширине, высота — по содержимому (одна длинная страница).
        // Запас снизу нужен, чтобы футер не «перепрыгивал» на вторую страницу
        // из-за особенностей разбиения flex-контейнера при печати.
        var minHeightInches = 297.0 / 25.4;
        var heightInches = Math.Max(minHeightInches, contentHeightPx / 96.0) + 0.6;
        printSettings.PageHeight = heightInches;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        if (File.Exists(path))
            File.Delete(path);

        var ok = await core.PrintToPdfAsync(path, printSettings);
        _lastPrintInfo = string.Create(CultureInfo.InvariantCulture,
            $"content={contentHeightPx:0}px page={printSettings.PageWidth:0.###}x{heightInches:0.###}in ok={ok} measure={_lastMeasureInfo}");

        return ok && File.Exists(path);
    }

    /// <summary>Ждёт, пока booklet.js разложит даты по сторонам.</summary>
    private async Task<bool> WaitForBookletReadyAsync()
    {
        if (!_webViewReady)
            return false;

        for (var attempt = 0; attempt < 120; attempt++)
        {
            try
            {
                var raw = await Preview.CoreWebView2.ExecuteScriptAsync(
                    "document.documentElement.dataset.afishaReady || ''");

                if (raw.Trim().Trim('"') == "1")
                {
                    await Task.Delay(200);
                    return true;
                }
            }
            catch
            {
                return false;
            }

            await Task.Delay(100);
        }

        return false;
    }

    private async Task<string> ReadDatasetAsync(string name)
    {
        try
        {
            var raw = await Preview.CoreWebView2.ExecuteScriptAsync(
                $"document.documentElement.dataset.{name} || ''");
            return raw.Trim().Trim('"');
        }
        catch
        {
            return "";
        }
    }

    /// <summary>PDF для буклета: A4 в альбомной ориентации, две страницы (лицо и оборот).</summary>
    private async Task<bool> ExportBookletPdfAsync(string path)
    {
        if (!await WaitForBookletReadyAsync())
        {
            _lastPrintInfo = "booklet: страница не готова";
            return false;
        }

        await Task.Delay(200);

        var core = Preview.CoreWebView2;
        var printSettings = core.Environment.CreatePrintSettings();
        printSettings.ShouldPrintBackgrounds = true;
        printSettings.ShouldPrintHeaderAndFooter = false;
        printSettings.PageWidth = (_vm.Settings.LayoutPageWidthMm + 0.4) / 25.4;
        printSettings.PageHeight = (_vm.Settings.LayoutPageHeightMm + 0.4) / 25.4;
        printSettings.MarginTop = 0;
        printSettings.MarginBottom = 0;
        printSettings.MarginLeft = 0;
        printSettings.MarginRight = 0;
        printSettings.Orientation = _vm.Settings.IsPortraitBooklet
            ? CoreWebView2PrintOrientation.Portrait
            : CoreWebView2PrintOrientation.Landscape;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        if (File.Exists(path))
            File.Delete(path);

        var front = await ReadDatasetAsync("afishaFrontCount");
        var entries = await ReadDatasetAsync("afishaEntries");
        var scale = await ReadDatasetAsync("afishaScale");
        var overflow = await ReadDatasetAsync("afishaOverflow");

        var ok = await core.PrintToPdfAsync(path, printSettings);
        _lastPrintInfo = string.Create(CultureInfo.InvariantCulture,
            $"booklet page={printSettings.PageWidth:0.###}x{printSettings.PageHeight:0.###}in " +
            $"front={front}/{entries} scale={scale} overflow={overflow} ok={ok}");

        return ok && File.Exists(path);
    }

    private async Task<double> MeasureContentHeightAsync()
    {
        const string script = """
            (() => {
              const b = document.body, h = document.documentElement;
              const poster = document.querySelector('.poster');
              const footer = document.querySelector('.footer');
              const y = window.scrollY || 0;
              return [
                b ? b.scrollHeight : 0,
                h ? h.scrollHeight : 0,
                poster ? Math.ceil(poster.getBoundingClientRect().height) : 0,
                poster ? Math.ceil(poster.getBoundingClientRect().bottom + y) : 0,
                footer ? Math.ceil(footer.getBoundingClientRect().bottom + y) : 0,
                window.innerHeight
              ];
            })()
            """;

        var raw = await Preview.CoreWebView2.ExecuteScriptAsync(script);
        try
        {
            var values = System.Text.Json.JsonSerializer.Deserialize<double[]>(raw);
            if (values is { Length: > 0 })
            {
                _lastMeasureInfo = string.Join(",", values.Select(v => v.ToString("0")));
                return values.Max();
            }
        }
        catch
        {
            // ignore
        }

        _lastMeasureInfo = raw;
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }

    // ---------------- Диалоги файлов ----------------

    private string? AskSavePath(string? currentPath)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить афишу",
            Filter = "Афиша (*.json)|*.json|Все файлы (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = string.IsNullOrEmpty(currentPath)
                ? Path.GetFileName(AppPaths.SuggestPosterFileName(_vm.Document.DateFrom))
                : Path.GetFileName(currentPath),
            InitialDirectory = Directory.Exists(AppPaths.DataRoot)
                ? AppPaths.DataRoot
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private string? AskOpenPath(string? currentPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Открыть афишу",
            Filter = "Афиша (*.json)|*.json|Все файлы (*.*)|*.*",
            InitialDirectory = Directory.Exists(AppPaths.DataRoot)
                ? AppPaths.DataRoot
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    // ---------------- Прочее ----------------

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N:
                    _vm.NewPosterCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.O:
                    _vm.OpenPosterCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.S:
                    _vm.SaveAsCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.E:
                    _ = ExportPdfAsync();
                    e.Handled = true;
                    break;
            }
        }
        else if (e.Key == Key.F5)
        {
            _vm.RefreshPreviewCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            _vm.Shutdown();
        }
        catch
        {
            // не мешаем закрытию
        }
    }

    private void AddPerformance_Click(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (CatalogGrid.Items.Count == 0)
                return;

            var item = CatalogGrid.Items[0];
            CatalogGrid.SelectedItem = item;
            CatalogGrid.ScrollIntoView(item);
            CatalogGrid.CurrentCell = new DataGridCellInfo(item, CatalogGrid.Columns[0]);
            CatalogGrid.BeginEdit();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    // ---------------- Обновление через GitHub ----------------

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_updateInProgress)
            return;

        var repository = UpdateService.DefaultRepository.Trim();

        if (repository.Length == 0)
        {
            UpdateStatusText.Text = "Репозиторий обновлений не задан в коде.";
            MessageBox.Show(this,
                "Репозиторий обновлений не настроен.\n\n" +
                "Укажите его один раз в файле Services\\UpdateService.cs:\n" +
                "public const string DefaultRepository = \"владелец/репозиторий\";\n\n" +
                "К релизу на GitHub нужно приложить файл Affiche Luspekaev.exe.",
                "Обновление", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _updateInProgress = true;
        if (sender is Button button)
            button.IsEnabled = false;

        try
        {
            UpdateStatusText.Text = "Проверяем GitHub…";

            var info = await UpdateService.CheckAsync(repository);
            var currentVersion = UpdateService.CurrentVersion;
            var current = UpdateService.CurrentVersionText;

            if (info is null)
            {
                UpdateStatusText.Text = "Опубликованных релизов пока нет.";
                MessageBox.Show(this,
                    "В репозитории ещё нет опубликованных релизов.\n" +
                    "Создайте релиз на GitHub и приложите к нему Affiche Luspekaev.exe.",
                    "Обновление", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (info.Version <= currentVersion)
            {
                UpdateStatusText.Text = $"Установлена последняя версия: {current}.";
                MessageBox.Show(this,
                    $"У вас уже последняя версия: {current}.\n\n" +
                    $"Последний релиз: {info.Tag}",
                    "Обновление", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(info.DownloadUrl))
            {
                UpdateStatusText.Text = "В релизе нет файла Affiche Luspekaev.exe.";
                MessageBox.Show(this,
                    $"Доступна версия {info.Tag}, но к релизу не приложен файл Affiche Luspekaev.exe.\n\n" +
                    "Добавьте собранный exe в assets релиза и повторите проверку.",
                    "Обновление", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var notes = string.IsNullOrWhiteSpace(info.Notes)
                ? ""
                : "\n\nЧто нового:\n" + TrimNotes(info.Notes);

            var confirm = MessageBox.Show(this,
                $"Доступна новая версия {info.Tag}.\n" +
                $"Установлена: {current}.\n" +
                notes +
                "\n\nСкачать и установить сейчас?\n" +
                "Программа закроется, заменит себя и запустится снова.",
                "Обновление", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
            {
                UpdateStatusText.Text = $"Доступна версия {info.Tag}. Обновление отложено.";
                return;
            }

            UpdateStatusText.Text = "Скачиваем обновление… 0 %";
            var progress = new Progress<double>(value =>
                UpdateStatusText.Text = $"Скачиваем обновление… {value:P0}");

            var file = await UpdateService.DownloadAsync(info.DownloadUrl, progress);

            UpdateStatusText.Text = "Устанавливаем и перезапускаем…";
            UpdateService.ApplyAndRestart(file);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = "Не удалось проверить обновление.";
            MessageBox.Show(this,
                ex.Message,
                "Обновление", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _updateInProgress = false;
            if (sender is Button button2)
                button2.IsEnabled = true;
        }
    }

    private static string TrimNotes(string notes)
    {
        const int limit = 600;
        var text = notes.Trim();
        return text.Length <= limit ? text : text[..limit].TrimEnd() + "…";
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this,
            "Affiche Luspekaev — генератор месячной афиши\n\n" +
            "Театр имени П. Б. Луспекаева\n\n" +
            "• буклет: две колонки на листе A4, двусторонняя печать\n" +
            "• контакты и QR-коды на обратной стороне\n" +
            "• справочник: название, автор, жанр, возраст, продолжительность, описание\n" +
            "• прежний A4-календарь с репертуаром\n" +
            "• живой предпросмотр и автосохранение после каждого действия\n" +
            "• обновление по кнопке из GitHub Releases\n\n" +
            $"Версия: {UpdateService.CurrentVersionText}\n" +
            $"Данные: {AppPaths.DataRoot}",
            "О программе", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ---------------- Скриншоты интерфейса (--ui-shot) ----------------

    private async Task RunUiShotAsync(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            await Task.Delay(800);
            SaveClientPng(Path.Combine(dir, "tab0-empty.png"));

            _vm.LoadSampleData(new DateTime(2026, 12, 1));
            await Task.Delay(800);

            _vm.SelectedPerformance = _vm.Document.Performances.FirstOrDefault();
            await Task.Delay(400);

            _vm.Settings.LayoutMode = PosterLayout.BookletA5;
            await Task.Delay(1200);
            var bookletPreview = Path.Combine(dir, "booklet-preview.png");
            await using (var stream = File.Create(bookletPreview))
            {
                await Preview.CoreWebView2.CapturePreviewAsync(
                    CoreWebView2CapturePreviewImageFormat.Png, stream);
            }

            for (var i = 0; i < MainTabs.Items.Count; i++)
            {
                MainTabs.SelectedIndex = i;
                await Task.Delay(700);
                SaveClientPng(Path.Combine(dir, $"tab{i}.png"));

                if (i == 2)
                {
                    SettingsScroll.ScrollToEnd();
                    await Task.Delay(500);
                    SaveClientPng(Path.Combine(dir, "tab2-contacts.png"));

                    WebsiteBox.BringIntoView();
                    WebsiteBox.Focus();
                    await Task.Delay(300);
                    SaveClientPng(Path.Combine(dir, "tab2-focus.png"));
                }
            }

            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "ui-shot.log"), "FAIL\n" + ex);
            }
            catch
            {
                // ignore
            }

            Application.Current.Shutdown(1);
        }
    }

    private void SaveClientPng(string path)
    {
        UpdateLayout();

        var dpi = VisualTreeHelper.GetDpi(this);
        var width = Math.Max(1, (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX));
        var height = Math.Max(1, (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY));

        var bitmap = new RenderTargetBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY,
            PixelFormats.Pbgra32);
        bitmap.Render(this);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    // ---------------- Автотест (--selftest) ----------------

    private async Task RunSelfTestAsync()
    {
        var outDir = AppPaths.SelfTestOutputDir;
        if (string.IsNullOrEmpty(outDir))
            return;

        try
        {
            Directory.CreateDirectory(outDir);

            _vm.Settings.LayoutMode = PosterLayout.CalendarA4;
            _vm.LoadSampleData(new DateTime(2026, 12, 1));
            var url = _vm.ForceRender();

            await Task.Delay(400);
            await NavigateAndWaitAsync(url);
            await Task.Delay(500);

            var pngPath = Path.Combine(outDir, "preview.png");
            await using (var stream = File.Create(pngPath))
            {
                await Preview.CoreWebView2.CapturePreviewAsync(
                    CoreWebView2CapturePreviewImageFormat.Png, stream);
            }

            var pdfPath = Path.Combine(outDir, "afisha.pdf");
            var pdfOk = await ExportPdfToFileAsync(pdfPath);
            var firstPrint = _lastPrintInfo;

            // Проверяем, что правка CSS на диске сама обновляет предпросмотр.
            var previewBefore = File.Exists(AppPaths.PreviewFile)
                ? File.GetLastWriteTimeUtc(AppPaths.PreviewFile)
                : DateTime.MinValue;
            var cssPath = Path.Combine(AppPaths.TemplateDir, "poster.css");
            var originalCss = File.ReadAllText(cssPath);
            File.AppendAllText(cssPath, "\n/* afisha-watch-test */\n");
            await Task.Delay(1500);
            var watchOk = File.Exists(AppPaths.PreviewFile) &&
                          File.GetLastWriteTimeUtc(AppPaths.PreviewFile) > previewBefore;
            File.WriteAllText(cssPath, originalCss);

            var autosaveOk = !string.IsNullOrEmpty(_vm.CurrentPath) &&
                             File.Exists(_vm.CurrentPath) &&
                             new FileInfo(_vm.CurrentPath).Length > 0;

            var timesOk = _vm.Document.Days.SelectMany(d => d.Slots)
                .All(s => !string.IsNullOrWhiteSpace(s.TimeText));

            // Месяц на шесть недель — проверяем, что длинная страница не обрезается.
            _vm.LoadSampleData(new DateTime(2026, 11, 1));
            var longUrl = _vm.ForceRender();
            await Task.Delay(400);
            await NavigateAndWaitAsync(longUrl);
            await Task.Delay(400);

            var longPdfPath = Path.Combine(outDir, "afisha-long.pdf");
            var longPdfOk = await ExportPdfToFileAsync(longPdfPath);
            var longPrint = _lastPrintInfo;

            var longPngPath = Path.Combine(outDir, "preview-long.png");
            await using (var stream = File.Create(longPngPath))
            {
                await Preview.CoreWebView2.CapturePreviewAsync(
                    CoreWebView2CapturePreviewImageFormat.Png, stream);
            }

            // Плотный месяц: много постановок в каждом дне — страница должна вырасти по высоте.
            _vm.LoadSampleData(new DateTime(2026, 12, 1));
            var tallIndex = 0;
            foreach (var day in _vm.Document.Days)
            {
                while (day.Slots.Count < 5)
                    day.Slots.Add(new Slot());

                foreach (var slot in day.Slots)
                    slot.Performance = _vm.Document.Performances[tallIndex++ % _vm.Document.Performances.Count];
            }

            var tallUrl = _vm.ForceRender();
            await Task.Delay(400);
            await NavigateAndWaitAsync(tallUrl);
            await Task.Delay(400);

            var tallPdfPath = Path.Combine(outDir, "afisha-tall.pdf");
            var tallPdfOk = await ExportPdfToFileAsync(tallPdfPath);
            var tallPrint = _lastPrintInfo;

            // Буклет A5: две половинки на A4, две стороны, автоматическая разбивка по высоте.
            _vm.Settings.LayoutMode = PosterLayout.BookletA5;
            _vm.LoadSampleData(new DateTime(2026, 12, 1));
            var bookletUrl = _vm.ForceRender();
            await Task.Delay(400);
            await NavigateAndWaitAsync(bookletUrl);

            var bookletReady = await WaitForBookletReadyAsync();
            var bookletFront = await ReadDatasetAsync("afishaFrontCount");
            var bookletEntries = await ReadDatasetAsync("afishaEntries");
            var bookletScale = await ReadDatasetAsync("afishaScale");
            var bookletOverflow = await ReadDatasetAsync("afishaOverflow");

            var bookletPngPath = Path.Combine(outDir, "booklet-preview.png");
            await using (var stream = File.Create(bookletPngPath))
            {
                await Preview.CoreWebView2.CapturePreviewAsync(
                    CoreWebView2CapturePreviewImageFormat.Png, stream);
            }

            var bookletPdfPath = Path.Combine(outDir, "booklet.pdf");
            var bookletPdfOk = await ExportPdfToFileAsync(bookletPdfPath);
            var bookletPrint = _lastPrintInfo;

            // Тот же буклет в альбомной ориентации (две A5 рядом).
            _vm.Settings.SheetOrientation = BookletOrientation.Landscape;
            var landscapeUrl = _vm.ForceRender();
            await Task.Delay(400);
            await NavigateAndWaitAsync(landscapeUrl);
            var landscapeReady = await WaitForBookletReadyAsync();
            var landscapePdfPath = Path.Combine(outDir, "booklet-landscape.pdf");
            var landscapePdfOk = await ExportPdfToFileAsync(landscapePdfPath);
            var landscapePrint = _lastPrintInfo;

            // Новая афиша: справочник должен сохраниться, слоты — по настройкам.
            _vm.NewPosterCommand.Execute(null);
            var newPath = _vm.CurrentPath;
            var newPosterOk = !string.IsNullOrEmpty(newPath) && File.Exists(newPath) &&
                              _vm.Document.Performances.Count > 0 &&
                              _vm.Document.Days.Count > 0 &&
                              _vm.Document.Days.Where(d => d.Date.DayOfWeek == DayOfWeek.Sunday)
                                  .All(d => d.Slots.Count == _vm.Settings.DefaultSlotsFor(DayOfWeek.Sunday));

            // Изменение периода: сетка пересобирается на выбранный диапазон.
            _vm.Document.DateFrom = new DateTime(2026, 12, 10);
            _vm.Document.DateTo = new DateTime(2026, 12, 20);
            _vm.GenerateDaysCommand.Execute(null);
            var generateOk = _vm.Document.Days.Count == 11;

            File.WriteAllText(Path.Combine(outDir, "selftest.log"),
                $"pdf_ok={pdfOk}\nprint={firstPrint}\n" +
                $"pdf_bytes={(File.Exists(pdfPath) ? new FileInfo(pdfPath).Length : 0)}\n" +
                $"png_bytes={(File.Exists(pngPath) ? new FileInfo(pngPath).Length : 0)}\n" +
                $"long_pdf_ok={longPdfOk}\nlong_print={longPrint}\n" +
                $"long_pdf_bytes={(File.Exists(longPdfPath) ? new FileInfo(longPdfPath).Length : 0)}\n" +
                $"long_png_bytes={(File.Exists(longPngPath) ? new FileInfo(longPngPath).Length : 0)}\n" +
                $"tall_pdf_ok={tallPdfOk}\ntall_print={tallPrint}\n" +
                $"tall_pdf_bytes={(File.Exists(tallPdfPath) ? new FileInfo(tallPdfPath).Length : 0)}\n" +
                $"template_watch={watchOk}\nautosave={autosaveOk}\ntimes={timesOk}\n" +
                $"booklet_ready={bookletReady}\nbooklet_front={bookletFront}/{bookletEntries}\n" +
                $"booklet_scale={bookletScale}\nbooklet_overflow={bookletOverflow}\n" +
                $"booklet_pdf_ok={bookletPdfOk}\nbooklet_print={bookletPrint}\n" +
                $"booklet_pdf_bytes={(File.Exists(bookletPdfPath) ? new FileInfo(bookletPdfPath).Length : 0)}\n" +
                $"landscape_ready={landscapeReady}\nlandscape_pdf_ok={landscapePdfOk}\nlandscape_print={landscapePrint}\n" +
                $"landscape_pdf_bytes={(File.Exists(landscapePdfPath) ? new FileInfo(landscapePdfPath).Length : 0)}\n" +
                $"new_poster={newPosterOk} ({Path.GetFileName(newPath ?? "")})\n" +
                $"generate_days={generateOk}\n");

            Application.Current.Shutdown(pdfOk && longPdfOk && tallPdfOk && bookletPdfOk && landscapePdfOk ? 0 : 2);
        }
        catch (Exception ex)
        {
            WriteSelfTestFailure(ex.ToString());
            Application.Current.Shutdown(1);
        }
    }

    private static void WriteSelfTestFailure(string message)
    {
        try
        {
            var dir = AppPaths.SelfTestOutputDir;
            if (string.IsNullOrEmpty(dir))
                return;

            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "selftest.log"), "FAIL\n" + message);
        }
        catch
        {
            // ignore
        }
    }
}
