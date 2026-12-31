using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using IndependentKnob.Windows;

namespace IndependentKnob.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class WindowsIconsTests : IDisposable
{
    static readonly string System32 = Environment.SystemDirectory;
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("IndependentKnobTests");
    readonly string app = "knob" + Guid.NewGuid().ToString("N");

    static WindowsIconsTests() => AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void Same_named_apps_in_different_folders_get_their_own_icon()
    {
        var icons = new WindowsIcons();
        var first = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));
        var second = WhileRunning(Path.Combine(System32, @"WindowsPowerShell\v1.0\powershell.exe"), "second", () => Png(icons));

        Assert.NotEmpty(first);
        Assert.NotEmpty(second);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Icon_is_kept_after_the_app_closes()
    {
        var icons = new WindowsIcons();
        var running = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));

        Assert.NotEmpty(running);
        Assert.Equal(running, Png(icons));
    }

    [Fact]
    public void Shell_icon_keeps_its_transparency()
    {
        var icon = WindowsIcons.ShellIcon(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));

        Assert.NotNull(icon);
        var alphas = Alphas(icon);
        Assert.Contains((byte)0, alphas);
        Assert.Contains((byte)255, alphas);
    }

    [Fact]
    public void Unknown_shell_item_has_no_icon()
    {
        Assert.Null(WindowsIcons.ShellIcon(@"shell:AppsFolder\not-installed!App"));
    }

    // Both exes are shells, which wait for input until killed.
    T WhileRunning<T>(string exe, string subfolder, Func<T> f)
    {
        string copy = Path.Combine(folder.CreateSubdirectory(subfolder).FullName, app + ".exe");
        File.Copy(exe, copy);
        using var process = Process.Start(new ProcessStartInfo(copy) { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        try
        {
            return f();
        }
        finally
        {
            process.Kill();
            process.WaitForExit();
        }
    }

    byte[] Png(WindowsIcons icons)
    {
        using var png = new MemoryStream();
        (icons.TryGet(app) as Bitmap)?.Save(png, new PngBitmapEncoderOptions());
        return png.ToArray();
    }

    static byte[] Alphas(Bitmap icon)
    {
        int stride = icon.PixelSize.Width * 4;
        var pixels = new byte[stride * icon.PixelSize.Height];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            icon.CopyPixels(new PixelRect(icon.PixelSize), pinned.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            pinned.Free();
        }
        return pixels.Where((_, i) => i % 4 == 3).ToArray();
    }
}
