using System.IO;
using NXDiagnostic.App.Services;

namespace NXDiagnostic.Tests;

public class FileLogTests
{
    [Fact]
    public void Log_stays_within_the_limit_and_keeps_the_newest_entries()
    {
        var folder = Directory.CreateTempSubdirectory("hwm-test");
        try
        {
            var path = Path.Combine(folder.FullName, "test.log");
            var log = new FileLog(path, maxBytes: 2000);
            for (var i = 0; i < 100; i++)
                log.Error($"entrada {i}", new InvalidOperationException("x"));

            Assert.InRange(new FileInfo(path).Length, 1, 2000);
            Assert.Contains("entrada 99", File.ReadAllText(path));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void Unwritable_location_is_ignored() =>
        new FileLog(@"Z:\no\existe\test.log").Error("x", new InvalidOperationException());
}
