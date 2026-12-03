using System.IO;
using System.Reflection;

namespace Afisha.Services;

/// <summary>
/// Работа с внешним HTML-шаблоном и CSS.
/// Файлы лежат в папке "Шаблон" рядом с данными программы и могут
/// редактироваться любым текстовым редактором. Изменения подхватываются сами.
/// </summary>
public sealed class TemplateService : IDisposable
{
    private const string DefaultHtmlResource = "Afisha.Templates.poster.html";
    private const string DefaultCssResource = "Afisha.Templates.poster.css";
    private const string DefaultBookletHtmlResource = "Afisha.Templates.booklet.html";
    private const string DefaultBookletCssResource = "Afisha.Templates.booklet.css";
    private const string DefaultBookletJsResource = "Afisha.Templates.booklet.js";
    private const string DefaultLogoResource = "Afisha.Templates.logo.jpg";
    private const string DefaultReadmeResource = "Afisha.Templates.README.md";

    /// <summary>Версия встроенных шаблонов. Меняется при обновлении дизайна.</summary>
    private const string TemplateVersion = "14";

    private FileSystemWatcher? _watcher;
    private System.Threading.Timer? _debounce;
    private readonly object _sync = new();
    private bool _disposed;

    public string TemplateDir => AppPaths.TemplateDir;
    public string HtmlPath => Path.Combine(TemplateDir, "poster.html");
    public string CssPath => Path.Combine(TemplateDir, "poster.css");
    public string BookletHtmlPath => Path.Combine(TemplateDir, "booklet.html");
    public string BookletCssPath => Path.Combine(TemplateDir, "booklet.css");
    public string BookletJsPath => Path.Combine(TemplateDir, "booklet.js");
    public string LogoPath => Path.Combine(TemplateDir, "logo.jpg");
    public string ReadmePath => Path.Combine(TemplateDir, "README.md");
    public string VersionPath => Path.Combine(TemplateDir, ".version");

    /// <summary>Шаблон изменился на диске (уже с задержкой на дозапись файла).</summary>
    public event Action? Changed;

    public void Initialize()
    {
        Directory.CreateDirectory(TemplateDir);

        var installedVersion = File.Exists(VersionPath)
            ? File.ReadAllText(VersionPath).Trim()
            : "";

        if (!string.Equals(installedVersion, TemplateVersion, StringComparison.Ordinal))
        {
            // Обновляем встроенный дизайн; старые файлы сохраняем в backup-*.
            BackupTemplates();

            WriteResource(HtmlPath, DefaultHtmlResource);
            WriteResource(CssPath, DefaultCssResource);
            WriteResource(BookletHtmlPath, DefaultBookletHtmlResource);
            WriteResource(BookletCssPath, DefaultBookletCssResource);
            WriteResource(BookletJsPath, DefaultBookletJsResource);
            WriteResourceIfMissing(LogoPath, DefaultLogoResource);

            try
            {
                File.WriteAllText(VersionPath, TemplateVersion);
            }
            catch
            {
                // версия не критична
            }
        }
        else
        {
            WriteResourceIfMissing(HtmlPath, DefaultHtmlResource);
            WriteResourceIfMissing(CssPath, DefaultCssResource);
            WriteResourceIfMissing(BookletHtmlPath, DefaultBookletHtmlResource);
            WriteResourceIfMissing(BookletCssPath, DefaultBookletCssResource);
            WriteResourceIfMissing(BookletJsPath, DefaultBookletJsResource);
            WriteResourceIfMissing(LogoPath, DefaultLogoResource);
        }

        // Памятку обновляем при каждом запуске, но не мешаем старту, если файл занят.
        try
        {
            WriteResource(ReadmePath, DefaultReadmeResource);
        }
        catch
        {
            // README не критичен для работы.
        }

        _watcher = new FileSystemWatcher(TemplateDir)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
        };
        _watcher.Changed += OnFileChanged;
        _watcher.Created += OnFileChanged;
        _watcher.Deleted += OnFileChanged;
        _watcher.Renamed += OnFileChanged;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Перезаписать шаблоны и стили встроенными версиями.</summary>
    public void RestoreDefaults()
    {
        WriteResource(HtmlPath, DefaultHtmlResource);
        WriteResource(CssPath, DefaultCssResource);
        WriteResource(BookletHtmlPath, DefaultBookletHtmlResource);
        WriteResource(BookletCssPath, DefaultBookletCssResource);
        WriteResource(BookletJsPath, DefaultBookletJsResource);
        WriteResource(ReadmePath, DefaultReadmeResource);

        try
        {
            File.WriteAllText(VersionPath, TemplateVersion);
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>Перед обновлением дизайна сохраняем старые файлы в подпапку backup-*.</summary>
    private void BackupTemplates()
    {
        var files = new[]
        {
            HtmlPath, CssPath, BookletHtmlPath, BookletCssPath, BookletJsPath, LogoPath
        };

        var existing = files.Where(File.Exists).ToList();
        if (existing.Count == 0)
            return;

        try
        {
            var backupDir = Path.Combine(
                TemplateDir, "backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));

            Directory.CreateDirectory(backupDir);

            foreach (var file in existing)
                File.Copy(file, Path.Combine(backupDir, Path.GetFileName(file)), overwrite: true);
        }
        catch
        {
            // Если бэкап не удался, всё равно продолжаем обновление.
        }
    }

    public bool FilesExist() => File.Exists(HtmlPath) && File.Exists(CssPath);

    public bool BookletFilesExist()
        => File.Exists(BookletHtmlPath) && File.Exists(BookletCssPath) && File.Exists(BookletJsPath);

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        var name = Path.GetFileName(e.FullPath);

        // Наш собственный файл предпросмотра не должен вызывать перерисовку.
        if (name.StartsWith('~'))
            return;

        var watched = new[]
        {
            "poster.html", "poster.css",
            "booklet.html", "booklet.css", "booklet.js",
            "logo.jpg", "qr.png"
        };

        if (!watched.Any(w => string.Equals(w, name, StringComparison.OrdinalIgnoreCase)))
            return;

        lock (_sync)
        {
            _debounce?.Dispose();
            _debounce = new System.Threading.Timer(_ => Changed?.Invoke(), null, 250, Timeout.Infinite);
        }
    }

    private static void WriteResourceIfMissing(string path, string resourceName)
    {
        if (!File.Exists(path))
            WriteResource(path, resourceName);
    }

    private static void WriteResource(string path, string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException($"Не найден встроенный ресурс {resourceName}.");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        stream.CopyTo(file);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnFileChanged;
            _watcher.Created -= OnFileChanged;
            _watcher.Deleted -= OnFileChanged;
            _watcher.Renamed -= OnFileChanged;
            _watcher.Dispose();
        }

        lock (_sync)
        {
            _debounce?.Dispose();
            _debounce = null;
        }
    }
}
