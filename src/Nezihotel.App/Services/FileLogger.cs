using System.IO;
using System.Text;

namespace Nezihotel.App.Services;

/// <summary>Append-only file logger for support diagnostics.</summary>
public sealed class FileLogger
{
    private readonly object _gate = new();
    private readonly string _logDirectory;

    public FileLogger()
    {
        _logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nezihotel",
            "logs");
    }

    public string? CurrentLogFilePath { get; private set; }

    public void Log(string level, string message)
    {
        Write($"[{level}] {message}");
    }

    public void LogException(string context, Exception exception)
    {
        Write($"[Hata] {context}: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}");
    }

    private void Write(string line)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(_logDirectory);
                var path = Path.Combine(_logDirectory, $"nezihotel-{DateTime.Now:yyyyMMdd}.log");
                CurrentLogFilePath = path;

                File.AppendAllText(
                    path,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch
        {
            // intentionally swallowed - logging must not break the workflow
        }
    }
}
