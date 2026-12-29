using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Core.Tests;

public class V4L2DeviceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "vision-tests-" + Guid.NewGuid().ToString("N"));

    public V4L2DeviceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string CreateNode(string sysfsRoot, string devRoot, string node, string label, string? index = "0")
    {
        var dir = Path.Combine(sysfsRoot, node);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "name"), label + "\n");
        if (index is not null)
            File.WriteAllText(Path.Combine(dir, "index"), index + "\n");
        Directory.CreateDirectory(devRoot);
        var devPath = Path.Combine(devRoot, node);
        File.WriteAllBytes(devPath, []);
        return devPath;
    }

    [Fact]
    public void Locator_FindsVisionDevice_AndIgnoresOtherCameras()
    {
        var sysfs = Path.Combine(_root, "sys");
        var dev = Path.Combine(_root, "dev");
        CreateNode(sysfs, dev, "video0", "USB Camera", "0");
        var expected = CreateNode(sysfs, dev, "video10", "Vision", "0");

        var actual = V4L2DeviceLocator.FindVirtualCameraDevice(null, sysfs, dev);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Locator_ThrowsMissingDevice_WhenLabelMissing()
    {
        var sysfs = Path.Combine(_root, "sys");
        var dev = Path.Combine(_root, "dev");
        CreateNode(sysfs, dev, "video0", "USB Camera", "0");

        var ex = Assert.Throws<VirtualCameraException>(() =>
            V4L2DeviceLocator.FindVirtualCameraDevice(null, sysfs, dev));
        Assert.Equal(VirtualCameraError.MissingDevice, ex.Error);
    }

    [Fact]
    public void Locator_UsesExplicitDeviceOverride()
    {
        var path = Path.Combine(_root, "custom-video");
        File.WriteAllBytes(path, []);

        Assert.Equal(path, V4L2DeviceLocator.FindVirtualCameraDevice(path, Path.Combine(_root, "missing"), Path.Combine(_root, "dev")));
    }

    [Fact]
    public void Locator_RejectsMissingExplicitDevice()
    {
        var path = Path.Combine(_root, "missing-video");
        var ex = Assert.Throws<VirtualCameraException>(() =>
            V4L2DeviceLocator.FindVirtualCameraDevice(path, _root, _root));
        Assert.Equal(VirtualCameraError.MissingDevice, ex.Error);
    }

    [LinuxFact]
    public void VirtualCamera_OnNonV4L2File_ReportsUnsupportedDevice()
    {
        var path = Path.Combine(_root, "not-a-device");
        File.WriteAllBytes(path, []);

        var ex = Assert.Throws<VirtualCameraException>(() => new V4L2VirtualCamera(devicePath: path));
        Assert.Equal(VirtualCameraError.UnsupportedDevice, ex.Error);
    }

    [Fact]
    public void VirtualCamera_OnMissingPath_ReportsMissingDevice()
    {
        var ex = Assert.Throws<VirtualCameraException>(() =>
            new V4L2VirtualCamera(devicePath: Path.Combine(_root, "absent")));
        Assert.Equal(VirtualCameraError.MissingDevice, ex.Error);
    }

    [Fact]
    public void Locator_RecognizesVirtualCardLabels()
    {
        Assert.True(V4L2DeviceLocator.IsVirtualCardLabel("Vision Virtual Camera"));
        Assert.True(V4L2DeviceLocator.IsVirtualCardLabel("Vision"));
        Assert.True(V4L2DeviceLocator.IsVirtualCardLabel("vision"));
        Assert.True(V4L2DeviceLocator.IsVirtualCardLabel("v4l2loopback"));
        Assert.False(V4L2DeviceLocator.IsVirtualCardLabel("USB Camera"));
    }

    [Theory]
    [InlineData(0x00000002u | 0x00020000u, true)]
    [InlineData(0x00000002u, false)]
    [InlineData(0x00020000u, false)]
    [InlineData(0u, false)]
    public void VirtualCamera_RequiresOutputAndReadWriteCapabilities(uint caps, bool expected)
    {
        Assert.Equal(expected, V4L2VirtualCamera.SupportsOutput(caps));
    }
}
