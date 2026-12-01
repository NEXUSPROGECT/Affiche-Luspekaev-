using System.IO;

namespace Afisha.Services;

/// <summary>
/// Пути к локальным данным. По умолчанию: Документы\Афиша.
/// Каталог можно переопределить ключом --data (используется автотестом).
/// </summary>
public static class AppPaths
{
    private static string? _dataRoot;

    public static string DataRoot => _dataRoot ??= Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Афиша");

    public static string TemplateDir => Path.Combine(DataRoot, "Шаблон");
    public static string ExportDir => Path.Combine(DataRoot, "PDF");
    public static string SettingsFile => Path.Combine(DataRoot, "Настройки.json");
    public static string DefaultPosterFile => Path.Combine(DataRoot, "Афиша.json");
    public static string PreviewFile => Path.Combine(TemplateDir, "~preview.html");
    public static string PreviewUrl => $"https://afisha.local/~preview.html?v={DateTime.Now.Ticks}";

    public static bool IsSelfTest { get; private set; }
    public static string? SelfTestOutputDir { get; private set; }
    public static string? UiShotDir { get; private set; }

    public static void Initialize(string? dataRoot = null, bool selfTest = false,
        string? selfTestOutput = null, string? uiShotDir = null)
    {
        if (!string.IsNullOrWhiteSpace(dataRoot))
            _dataRoot = Path.GetFullPath(dataRoot);

        IsSelfTest = selfTest;
        SelfTestOutputDir = selfTestOutput;
        UiShotDir = uiShotDir;
    }

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(TemplateDir);
        Directory.CreateDirectory(ExportDir);
    }

    public static string SuggestPosterFileName(DateTime monthDate)
    {
        var name = $"Афиша {Models.RussianDate.MonthAndYearTitle(monthDate)}.json";
        return Path.Combine(DataRoot, SanitizeFileName(name));
    }

    public static string SuggestPdfFileName(DateTime monthDate)
    {
        var name = $"Афиша {Models.RussianDate.MonthAndYearTitle(monthDate)}.pdf";
        return Path.Combine(ExportDir, SanitizeFileName(name));
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        return name;
    }
}
