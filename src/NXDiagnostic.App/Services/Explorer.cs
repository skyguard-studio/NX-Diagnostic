using System.Diagnostics;
using System.IO;

namespace NXDiagnostic.App.Services;

/// <summary>Opens things through Explorer, so they do not inherit administrator rights from this program.</summary>
public static class Explorer
{
    public static void Open(string target) => Run($"\"{target}\"");

    public static void Select(string path) => Run($"/select,\"{path}\"");

    private static void Run(string arguments) =>
        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), arguments).Dispose();
}
