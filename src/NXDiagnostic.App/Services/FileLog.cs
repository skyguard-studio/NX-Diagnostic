using System.IO;

namespace NXDiagnostic.App.Services;

/// <summary>Small error log next to the executable. If it cannot be written, the program goes on without it.</summary>
public sealed class FileLog(string path, long maxBytes = 1024 * 1024)
{
    private readonly Lock _gate = new();

    public static FileLog NextToExecutable() => new(Path.Combine(AppContext.BaseDirectory, "NXDiagnostic.log"));

    public void Error(string context, Exception exception)
    {
        var entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {context}: {exception}{Environment.NewLine}";
        lock (_gate)
        {
            try
            {
                // Start over when full: the latest errors are the useful ones.
                var file = new FileInfo(path);
                if (file.Exists && file.Length + System.Text.Encoding.UTF8.GetByteCount(entry) > maxBytes)
                    file.Delete();
                File.AppendAllText(path, entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Read-only media is a supported case.
            }
        }
    }
}
