using NXDiagnostic.Core.Formatting;

namespace NXDiagnostic.Tests;

public class FormattingTests
{
    [Theory]
    [InlineData("Default string")]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("to be filled by o.e.m")]
    [InlineData("System Serial Number")]
    [InlineData("Unknown")]
    [InlineData("00000000")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Placeholder_text_becomes_null(string? raw) => Assert.Null(ValueCleaner.Clean(raw));

    [Fact]
    public void Real_text_is_trimmed() => Assert.Equal("TEAMGROUP-UD4-3200", ValueCleaner.Clean("TEAMGROUP-UD4-3200  "));

    [Theory]
    [InlineData(17179869184UL, "16 GB")]
    [InlineData(4194304UL, "4 MB")]
    [InlineData(1610612736UL, "1,5 GB")]
    [InlineData(512UL, "512 B")]
    public void Binary_sizes(ulong bytes, string expected) => Assert.Equal(expected, Format.Bytes(bytes));

    [Theory]
    [InlineData(1000207286272UL, "1 TB")]
    [InlineData(500107862016UL, "500,1 GB")]
    public void Decimal_sizes_match_the_drive_label(ulong bytes, string expected) =>
        Assert.Equal(expected, Format.DecimalBytes(bytes));

    [Fact]
    public void Other_units()
    {
        Assert.Equal("3,7 GHz", Format.Megahertz(3700));
        Assert.Equal("1 Gbps", Format.BitsPerSecond(1_000_000_000));
        Assert.Equal("866,7 Mbps", Format.BitsPerSecond(866_700_000));
        Assert.Equal("03/09/2025", Format.Date(new DateTime(2025, 9, 3)));
        Assert.Equal("Sí", Format.YesNo(true));
        Assert.Equal("87,5 %", Format.Percent(87.5));
    }

    [Fact]
    public void Missing_values_stay_missing()
    {
        Assert.Null(Format.Bytes(null));
        Assert.Null(Format.DecimalBytes(0));
        Assert.Null(Format.Megahertz(0));
        Assert.Null(Format.BitsPerSecond(ulong.MaxValue));
        Assert.Null(Format.Date(null));
        Assert.Null(Format.YesNo(null));
    }
}
