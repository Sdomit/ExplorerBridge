using System.Globalization;
using System.IO;

namespace ExplorerBridge.Services;

public sealed class LogService
{
    private readonly object _syncRoot = new();

    public LogService(string? logDirectory = null)
    {
        LogDirectory = logDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ExplorerBridge",
            "logs");
        Directory.CreateDirectory(LogDirectory);
    }

    public string LogDirectory { get; }

    public void Info(string message) => Write("INFO", message);

    public void Error(string message, Exception? exception = null)
    {
        var fullMessage = exception is null
            ? message
            : $"{message} ({exception.GetType().Name}: {exception.Message})";
        Write("ERROR", fullMessage);
    }

    private void Write(string level, string message)
    {
        var timestamp = DateTimeOffset.Now;
        var filePath = Path.Combine(LogDirectory, $"{timestamp:yyyy-MM-dd}.log");
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{timestamp:O} [{level}] {message}{Environment.NewLine}");

        lock (_syncRoot)
        {
            File.AppendAllText(filePath, line);
        }
    }
}
