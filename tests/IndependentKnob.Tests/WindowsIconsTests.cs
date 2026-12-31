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
        var icons = new WindowsIcons(new Settings());
        var first = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));
        var second = WhileRunning(Path.Combine(System32, @"WindowsPowerShell\v1.0\powershell.exe"), "second", () => Png(icons));

        Assert.NotEmpty(first);
        Assert.NotEmpty(second);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Icon_is_kept_after_the_app_closes()
    {
        var icons = new WindowsIcons(new Settings());
        var running = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));

        Assert.NotEmpty(running);
        Assert.Equal(running, Png(icons));
    }

    [Fact]
    public void Chosen_picture_or_program_replaces_the_automatic_icon()
    {
        string picture = Path.Combine(folder.FullName, "picture.png");
        using (var bitmap = new System.Drawing.Bitmap(8, 8)) bitmap.Save(picture);
        var settings = new Settings { Apps = [new(app, app)] };
        var icons = new WindowsIcons(settings);

        var automatic = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));
        settings.Apps[0] = settings.Apps[0] with { Icon = picture };
        var fromPicture = Png(icons);
        settings.Apps[0] = settings.Apps[0] with { Icon = Path.Combine(System32, @"WindowsPowerShell\v1.0\powershell.exe") };
        var fromProgram = Png(icons);

        Assert.NotEmpty(fromPicture);
        Assert.NotEmpty(fromProgram);
        Assert.Equal(3, new[] { automatic, fromPicture, fromProgram }.DistinctBy(Convert.ToBase64String).Count());
    }

    [Theory]
    [InlineData("broken.png", null)]
    [InlineData("broken.png", "not a picture")]
    [InlineData("broken.exe", null)]
    [InlineData("broken.exe", "not a program")]
    [InlineData("broken.ico", null)]
    [InlineData("broken.ico", "not an icon")]
    public void Missing_or_unreadable_chosen_file_falls_back_to_the_automatic_icon(string name, string? content)
    {
        string file = Path.Combine(folder.FullName, name);
        if (content != null) File.WriteAllText(file, content);
        var settings = new Settings { Apps = [new(app, app)] };
        var icons = new WindowsIcons(settings);
        var automatic = WhileRunning(Path.Combine(System32, "cmd.exe"), "first", () => Png(icons));

        settings.Apps[0] = settings.Apps[0] with { Icon = file };

        Assert.Null(icons.FromFile(file));
        Assert.Equal(automatic, Png(icons));
    }

    [Fact]
    public void Ico_file_can_be_chosen()
    {
        string file = Path.Combine(folder.FullName, "chosen.ico");
        using (var stream = File.Create(file)) System.Drawing.SystemIcons.Application.Save(stream);

        Assert.NotNull(new WindowsIcons(new Settings()).FromFile(file));
    }

    [Fact]
    public void Program_that_may_not_be_read_has_no_icon()
    {
        string file = Path.Combine(folder.FullName, "private.exe");
        File.Copy(Path.Combine(System32, "cmd.exe"), file);
        var info = new FileInfo(file);
        var security = info.GetAccessControl();
        var deny = new System.Security.AccessControl.FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User!,
            System.Security.AccessControl.FileSystemRights.ReadData, System.Security.AccessControl.AccessControlType.Deny);
        security.AddAccessRule(deny);
        info.SetAccessControl(security);

        Assert.Null(new WindowsIcons(new Settings()).FromFile(file));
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
