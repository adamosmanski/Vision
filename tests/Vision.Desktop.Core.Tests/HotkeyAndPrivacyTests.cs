using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

public class HotkeyAndPrivacyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+T", true, true, false, false, "T")]
    [InlineData("ctrl + shift + f5", true, false, true, false, "F5")]
    [InlineData("Alt+Meta+7", false, true, false, true, "7")]
    public void Hotkey_ParsesSavedText(string text, bool control, bool alt, bool shift, bool meta, string key)
    {
        Assert.True(HotkeyBinding.TryParse(text, out var binding));
        Assert.Equal(new HotkeyBinding(control, alt, shift, meta, key), binding);
        Assert.True(HotkeyBinding.TryParse(binding.Serialize(), out var again));
        Assert.Equal(binding, again);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("T")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Space")]
    [InlineData("Hyper+T")]
    [InlineData("Ctrl+F13")]
    public void Hotkey_RejectsInvalidText(string? text) => Assert.False(HotkeyBinding.TryParse(text, out _));

    [Fact]
    public void Hotkey_NeedsAModifier()
    {
        Assert.Null(HotkeyBinding.Create(false, false, false, false, "T"));
        Assert.NotNull(HotkeyBinding.Create(true, false, false, false, "D5"));
        Assert.Equal("5", HotkeyBinding.Create(true, false, false, false, "D5")!.Key);
        Assert.Equal("3", HotkeyBinding.Create(true, false, false, false, "NumPad3")!.Key);
    }

    [Fact]
    public void Hotkey_MapsToPlatformKeys()
    {
        var letter = new HotkeyBinding(true, true, false, false, "T");
        var digit = new HotkeyBinding(true, false, false, false, "4");
        var function = new HotkeyBinding(false, true, false, false, "F2");

        Assert.Equal(0x54, letter.WindowsVirtualKey);
        Assert.Equal(0x34, digit.WindowsVirtualKey);
        Assert.Equal(0x71, function.WindowsVirtualKey);
        Assert.Equal(0x74UL, letter.X11Keysym);
        Assert.Equal(0x34UL, digit.X11Keysym);
        Assert.Equal(0xFFBFUL, function.X11Keysym);
    }

    [Fact]
    public void Privacy_FreezeKeepsTheFirstFrame()
    {
        using var curtain = new PrivacyCurtain { Mode = PrivacyMode.Freeze };
        var first = Frame(40);
        var second = Frame(200);

        var a = curtain.Apply(first).ToArray();
        var b = curtain.Apply(second);

        Assert.Equal(first, a);
        Assert.Equal(first, b);

        curtain.Reset();
        Assert.Equal(second, curtain.Apply(second));
    }

    [Fact]
    public void Privacy_BlurHidesDetails()
    {
        using var curtain = new PrivacyCurtain { Mode = PrivacyMode.Blur };
        var frame = new byte[OutputFormat.BufferSize];
        for (int i = 0; i < frame.Length; i += 3)
            frame[i] = (byte)((i / 3 % OutputFormat.Width) % 2 == 0 ? 255 : 0);

        var output = curtain.Apply(frame);

        Assert.Equal(OutputFormat.BufferSize, output.Length);
        int row = OutputFormat.Height / 2 * OutputFormat.Stride;
        int contrast = Math.Abs(output[row] - output[row + 3]);
        Assert.True(contrast < 40, $"contrast {contrast}");
    }

    private static byte[] Frame(byte value)
    {
        var frame = new byte[OutputFormat.BufferSize];
        Array.Fill(frame, value);
        return frame;
    }
}
