using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DrawingIcon = System.Drawing.Icon;
using DrawingImage = System.Drawing.Image;

namespace IndependentKnob.Windows;

// Store apps: the Start menu icon, as their .exe often has none. Other apps: the first icon in the .exe.
[SupportedOSPlatform("windows")]
public sealed class WindowsIcons(Settings settings) : IAppIcons
{
    const int Size = 64;

    // Remembers the path too: two installs can share a process name (e.g. two versions of WoW) but not an icon.
    // Kept after the app closes, so the settings list still shows it.
    readonly Dictionary<string, (string Path, IImage? Icon)> cache = new(StringComparer.OrdinalIgnoreCase);

    // Unreadable files are remembered too, so a broken one isn't read again on every turn of the knob.
    readonly Dictionary<string, IImage?> chosen = new(StringComparer.OrdinalIgnoreCase);

    // Always reads the file again, so picking the same file after editing it shows the new picture.
    public IImage? FromFile(string path) => chosen[path] =
        Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".ico" ? ExeIcon(path) : Picture(path);

    public IImage? TryGet(string app)
    {
        if (settings.Apps.Find(a => Settings.Same(a.ProcessName, app))?.Icon is { } file
            && (chosen.TryGetValue(file, out var icon) ? icon : FromFile(file)) is { } picked) return picked;

        cache.TryGetValue(app, out var known);
        var processes = Process.GetProcessesByName(app);
        try
        {
            foreach (var process in processes)
            {
                if (Locate(process.Id) is not var (path, storeId)) continue;
                if (!Settings.Same(path, known.Path))
                    cache[app] = known = (path, (storeId == null ? null : ShellIcon($@"shell:AppsFolder\{storeId}")) ?? ExeIcon(path));
                break;
            }
            return known.Icon;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    // Process.MainModule asks for more access than elevated apps and protected games allow; this doesn't.
    static unsafe (string Path, string? StoreId)? Locate(int pid)
    {
        nint process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (process == 0) return null;
        try
        {
            const int Capacity = 1024;
            char* buffer = stackalloc char[Capacity];
            uint length = Capacity;
            if (!Native.QueryFullProcessImageNameW(process, 0, buffer, ref length)) return null;
            string path = new(buffer, 0, (int)length);
            length = Capacity;
            return (path, Native.GetApplicationUserModelId(process, ref length, buffer) == 0 ? new string(buffer) : null);
        }
        finally
        {
            Native.CloseHandle(process);
        }
    }

    static Bitmap? Picture(string path)
    {
        try
        {
            // Not Bitmap.DecodeToWidth: it throws NullReferenceException for files that aren't pictures.
            using var full = new Bitmap(path);
            double scale = (double)Size / Math.Max(full.PixelSize.Width, full.PixelSize.Height);
            return full.CreateScaledBitmap(new PixelSize(
                Math.Max(1, (int)(full.PixelSize.Width * scale)), Math.Max(1, (int)(full.PixelSize.Height * scale))));
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static Bitmap? ExeIcon(string path)
    {
        try
        {
            using var icon = DrawingIcon.ExtractIcon(path, 0, Size);
            if (icon == null) return null;
            using var bitmap = icon.ToBitmap();
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            png.Position = 0;
            return new Bitmap(png);
        }
        catch (Exception e) when (e is ExternalException or ArgumentException or IOException)
        {
            return null;
        }
    }

    internal static Bitmap? ShellIcon(string item)
    {
        if (Native.SHCreateItemFromParsingName(item, 0, typeof(IShellItemImageFactory).GUID, out var factory) != 0) return null;
        if (factory!.GetImage(new() { Width = Size, Height = Size }, Native.SIIGBF_ICONONLY, out nint handle) != 0) return null;
        try
        {
            using var bitmap = DrawingImage.FromHbitmap(handle);
            // Read in its own format: GDI+ calls it opaque, but the shell's transparency is still in the fourth byte.
            var bits = bitmap.LockBits(new(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, bitmap.PixelFormat);
            try
            {
                return new Bitmap(PixelFormats.Bgra8888, AlphaFormat.Premul, bits.Scan0, new(bits.Width, bits.Height), new(96, 96), bits.Stride);
            }
            finally
            {
                bitmap.UnlockBits(bits);
            }
        }
        catch (Exception e) when (e is ExternalException or ArgumentException)
        {
            return null;
        }
        finally
        {
            Native.DeleteObject(handle);
        }
    }
}
