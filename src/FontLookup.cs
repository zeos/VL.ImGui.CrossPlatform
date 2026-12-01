using SkiaSharp;
using VL.Lib.Text;

namespace VL.ImGui.CrossPlatform;

/// <summary>
/// Font data for the ImGui region where VL.ImGui finds no font by name (its lookup is DirectWrite, Windows only):
/// files registered by Font File (Cross-Platform) first, then the system's fonts through SkiaSharp's font manager,
/// with Windows family names mapped to their usual counterparts on macOS and Linux. VL.ImGui's default, Segoe UI, becomes
/// Inter: the system's if it has it, else the copy in this assembly (OFL), so the UI looks the same on every Mac and
/// Linux. Bytes are read once per family and style. Main thread.
/// </summary>
internal static class FontLookup
{
    /// <summary>Windows family names and what to ask for instead on macOS and Linux, in order.</summary>
    static readonly Dictionary<string, string[]> s_map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Segoe UI"] = [BundledFamily, "Helvetica Neue", "Helvetica", "DejaVu Sans", "Liberation Sans", "Noto Sans", "sans-serif"],
        ["Tahoma"] = ["Helvetica Neue", "Helvetica", "DejaVu Sans", "Liberation Sans", "sans-serif"],
        ["Verdana"] = ["Verdana", "DejaVu Sans", "sans-serif"],
        ["Arial"] = ["Arial", "Helvetica", "Liberation Sans", "DejaVu Sans", "sans-serif"],
        ["Calibri"] = ["Helvetica Neue", "Carlito", "Liberation Sans", "sans-serif"],
        ["Times New Roman"] = ["Times New Roman", "Times", "Liberation Serif", "DejaVu Serif", "serif"],
        ["Consolas"] = ["Menlo", "Monaco", "DejaVu Sans Mono", "Liberation Mono", "monospace"],
        ["Courier New"] = ["Courier New", "Courier", "Liberation Mono", "DejaVu Sans Mono", "monospace"],
        ["Lucida Console"] = ["Menlo", "Monaco", "DejaVu Sans Mono", "monospace"],
    };

    /// <summary>The UI font where a region asks for none (VL.ImGui's default on Windows is the system's, Segoe UI).</summary>
    public const string DefaultFamily = "Segoe UI";

    /// <summary>The family in this assembly (Inter 4.1 Regular, SIL Open Font License 1.1): Segoe UI's stand-in.</summary>
    public const string BundledFamily = "Inter";

    static byte[]? s_bundled;

    /// <summary>The bundled Inter, read once from the assembly's resources.</summary>
    internal static byte[]? Bundled()
    {
        if (s_bundled != null)
            return s_bundled;
        using var stream = typeof(FontLookup).Assembly.GetManifestResourceStream("Inter-Regular.ttf");
        if (stream is null)
            return null;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return s_bundled = memory.ToArray();
    }

    /// <summary>The names asked for, in order: a registered file's family as given, then the mapped ones, then the
    /// name itself, then the platform's sans-serif. Tests.</summary>
    internal static IEnumerable<string> Candidates(string? family)
    {
        if (string.IsNullOrWhiteSpace(family))
            family = DefaultFamily;
        if (s_map.TryGetValue(family, out var mapped))
        {
            foreach (var name in mapped)
                yield return name;
        }
        yield return family;
        yield return "sans-serif";
    }

    static readonly Dictionary<(string, FontStyle), (byte[]? Bytes, int Index)> s_cache = new();

    /// <summary>
    /// The font file bytes for <paramref name="family"/> in <paramref name="style"/> and the face's index in them (a
    /// collection such as a .ttc): a registered file, else the best system match. Null when there is none (the caller
    /// keeps ImGui's built-in font). Cached.
    /// </summary>
    public static byte[]? Find(string? family, FontStyle style, out int index, out string source)
    {
        index = 0;
        if (FontRegistry.TryGet(family ?? "", out var path))
        {
            source = path;
            return FontRegistry.Bytes(path);
        }
        foreach (var candidate in Candidates(family))
        {
            var key = (candidate, style);
            if (!s_cache.TryGetValue(key, out var found))
            {
                found = Load(candidate, style);
                // Inter: the system's, else this assembly's (Regular for every style: ImGui has no synthetic bold)
                if (found.Bytes is null && string.Equals(candidate, BundledFamily, StringComparison.OrdinalIgnoreCase))
                    found = (Bundled(), 0);
                s_cache[key] = found;
            }
            if (found.Bytes != null)
            {
                (source, index) = (candidate, found.Index);
                return found.Bytes;
            }
        }
        source = "";
        return null;
    }

    static (byte[]?, int) Load(string family, FontStyle style)
    {
        try
        {
            var skStyle = style switch
            {
                FontStyle.Bold => SKFontStyle.Bold,
                FontStyle.Italic => SKFontStyle.Italic,
                FontStyle.BoldItalic => SKFontStyle.BoldItalic,
                _ => SKFontStyle.Normal,
            };
            using var typeface = SKFontManager.Default.MatchFamily(family, skStyle);
            // MatchFamily may hand back the platform's default for an unknown name: only an exact family counts, except
            // for the generic names, which are meant to match anything
            if (typeface is null || (!IsGeneric(family) && !string.Equals(typeface.FamilyName, family, StringComparison.OrdinalIgnoreCase)))
                return (null, 0);
            // The whole file, and for a collection (.ttc) the face's index in it, which ImGui takes as FontNo
            using var stream = typeface.OpenStream(out var index);
            if (stream is null)
                return (null, 0);
            var length = stream.Length;
            if (length <= 0)
                return (null, 0);
            var bytes = new byte[length];
            var read = stream.Read(bytes, length);
            return read == length ? (bytes, index) : (null, 0);
        }
        catch (Exception)
        {
            return (null, 0);
        }
    }

    static bool IsGeneric(string family) => family is "sans-serif" or "serif" or "monospace";
}
