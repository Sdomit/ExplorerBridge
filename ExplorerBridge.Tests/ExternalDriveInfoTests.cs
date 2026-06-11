using System.IO;
using ExplorerBridge.Models;

namespace ExplorerBridge.Tests;

public sealed class ExternalDriveInfoTests
{
    [Theory]
    [InlineData("External HDD", "USB", DriveType.Fixed, "HDD Drives")]
    [InlineData("USB Key", "USB", DriveType.Removable, "USB Devices")]
    [InlineData("External SSD", "USB", DriveType.Fixed, "USB Devices")]
    [InlineData("External SSD", "SCSI", DriveType.Fixed, "Other External Drives")]
    public void ClassifyDeviceCategoryUsesDetectedTypeAndConnectionSignals(
        string detectedType,
        string interfaceType,
        DriveType driveType,
        string expectedCategory)
    {
        var actual = ExternalDriveInfo.ClassifyDeviceCategory(detectedType, interfaceType, driveType);

        Assert.Equal(expectedCategory, actual);
    }
}
