using ExplorerBridge.Utilities;

namespace ExplorerBridge.Tests;

public sealed class ByteFormatterTests
{
    [Theory]
    [InlineData(-1, "0 B")]
    [InlineData(0, "0 B")]
    [InlineData(1, "1 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1_073_741_824, "1 GB")]
    public void FormatUsesReadableBinaryUnits(long bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.Format(bytes));
    }
}
