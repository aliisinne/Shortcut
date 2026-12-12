using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Shortcut.Infrastructure.Windows;

public sealed class ShellIconExtractor
{
    private const int MaxCacheEntries = 512;
    private readonly ConcurrentDictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ImageSource? GetIconForPath(string? path, bool isDirectory = false)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        // For regular files with generic extensions (not .exe/.lnk/.ico), key by extension to save memory & time
        string ext = Path.GetExtension(path);
        bool perFileIcon = isDirectory == false &&
            (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
             ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
             ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
             ext.Equals(".msc", StringComparison.OrdinalIgnoreCase));

        string cacheKey = isDirectory
            ? "__folder__"
            : (perFileIcon ? path : (string.IsNullOrEmpty(ext) ? "__file__" : $"ext:{ext.ToLowerInvariant()}"));

        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        if (_cache.Count >= MaxCacheEntries)
        {
            _cache.Clear();
        }

        var extracted = ExtractIconSafe(path, isDirectory, perFileIcon);
        _cache[cacheKey] = extracted;
        return extracted;
    }

    private static ImageSource? ExtractIconSafe(string path, bool isDirectory, bool existsOnDiskPreferred)
    {
        var shinfo = new NativeMethods.SHFILEINFO();
        uint flags = NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_LARGEICON;
        uint attrs = isDirectory ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY : NativeMethods.FILE_ATTRIBUTE_NORMAL;

        if (!existsOnDiskPreferred || (!File.Exists(path) && !Directory.Exists(path)))
        {
            flags |= NativeMethods.SHGFI_USEFILEATTRIBUTES;
        }

        IntPtr result = NativeMethods.SHGetFileInfo(
            isDirectory ? "folder" : path,
            attrs,
            ref shinfo,
            (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
            flags);

        if (result == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                shinfo.hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(32, 32));
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
        finally
        {
            NativeMethods.DestroyIcon(shinfo.hIcon);
        }
    }
}
