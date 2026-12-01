using System.IO;
using System.Windows;
using System.Windows.Threading;
using Afisha.Services;

namespace Afisha;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        string? dataDir = null;
        string? selfTestOutput = null;
        string? uiShotDir = null;

        for (var i = 0; i < e.Args.Length; i++)
        {
            switch (e.Args[i])
            {
                case "--data" when i + 1 < e.Args.Length:
                    dataDir = e.Args[++i];
                    break;

                case "--selftest":
                    selfTestOutput = i + 1 < e.Args.Length && !e.Args[i + 1].StartsWith("--")
                        ? e.Args[++i]
                        : Path.Combine(Path.GetTempPath(), "afisha-selftest");
                    break;

                case "--ui-shot":
                    uiShotDir = i + 1 < e.Args.Length && !e.Args[i + 1].StartsWith("--")
                        ? e.Args[++i]
                        : Path.Combine(Path.GetTempPath(), "afisha-ui-shot");
                    break;
            }
        }

        // Автотест всегда работает в своей папке, чтобы не трогать данные пользователя.
        if (selfTestOutput is not null && string.IsNullOrWhiteSpace(dataDir))
            dataDir = Path.Combine(selfTestOutput, "data");

        AppPaths.Initialize(dataDir, selfTestOutput is not null, selfTestOutput, uiShotDir);
        AppPaths.EnsureCreated();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataRoot);
            File.AppendAllText(
                Path.Combine(AppPaths.DataRoot, "Ошибки.log"),
                $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}] {e.Exception}\n\n");
        }
        catch
        {
            // журнал недоступен — не мешаем показать сообщение
        }

        MessageBox.Show(
            "Произошла непредвиденная ошибка.\n\n" + e.Exception.Message +
            "\n\nПодробности записаны в файл «Ошибки.log» в папке данных.",
            "Affiche Luspekaev",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
