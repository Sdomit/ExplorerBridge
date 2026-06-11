using ExplorerBridge.Services;

namespace ExplorerBridge.Tests;

public sealed class ExternalDriveServiceTests
{
    [Theory]
    [InlineData("SCSI", "", "External hard disk media", "SanDisk Extreme", null, true)]
    [InlineData("SCSI", "", "Fixed hard disk media", "SanDisk Extreme", 7, true)]
    [InlineData("IDE", "SCSI\\DISK&VEN_WDC", "Fixed hard disk media", "WDC WD10SPZX", 11, false)]
    [InlineData("USB", "USBSTOR\\DISK", "", "General UDisk", null, true)]
    [InlineData("SD", "", "", "Card Reader", null, true)]
    public void IsExternalDiskCombinesWmiAndStorageBusSignals(
        string interfaceType,
        string pnpDeviceId,
        string mediaType,
        string model,
        int? storageBusType,
        bool expected)
    {
        var actual = ExternalDriveService.DiskMetadata.IsExternalDisk(
            interfaceType,
            pnpDeviceId,
            mediaType,
            model,
            storageBusType);

        Assert.Equal(expected, actual);
    }
}
