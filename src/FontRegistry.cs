namespace VL.ImGui.CrossPlatform;

/// <summary>
/// Font files registered under a family name by Font File (Cross-Platform): the ImGui font swap uses them before the
/// system's fonts. A change bumps <see cref="Version"/>, and regions using the swap build their fonts again. Main thread.
/// </summary>
internal static class FontRegistry
{
    static readonly Dictionary<string, string> s_files = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, byte[]?> s_bytes = new(StringComparer.Ordinal);

    /// <summary>Changes on every registration change.</summary>
    public static int Version { get; private set; }

    public static bool TryGet(string family, out string path) => s_files.TryGetValue(family, out path!);

    /// <summary>Registers <paramref name="path"/> under <paramref name="family"/>; an empty path removes the family.</summary>
    public static void Set(string family, string? path)
    {
        if (string.IsNullOrWhiteSpace(family))
            return;
        if (string.IsNullOrEmpty(path))
        {
            if (s_files.Remove(family))
                Version++;
            return;
        }
        if (s_files.TryGetValue(family, out var old) && string.Equals(old, path, StringComparison.Ordinal))
            return;
        s_files[family] = path;
        s_bytes.Remove(path);
        Version++;
    }

    /// <summary>Removes <paramref name="family"/> if it still points to <paramref name="path"/>.</summary>
    public static void Remove(string family, string path)
    {
        if (s_files.TryGetValue(family, out var current) && string.Equals(current, path, StringComparison.Ordinal))
        {
            s_files.Remove(family);
            Version++;
        }
    }

    /// <summary>The file's bytes, read once; null when it cannot be read.</summary>
    public static byte[]? Bytes(string path)
    {
        if (!s_bytes.TryGetValue(path, out var bytes))
        {
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception)
            {
                bytes = null;
            }
            s_bytes[path] = bytes;
        }
        return bytes;
    }

    /// <summary>Tests: back to nothing registered.</summary>
    internal static void Clear()
    {
        s_files.Clear();
        s_bytes.Clear();
        Version++;
    }
}
