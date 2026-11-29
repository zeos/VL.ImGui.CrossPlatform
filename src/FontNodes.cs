using Microsoft.Extensions.Logging;
using SkiaSharp;
using VL.Core;
using VL.Core.Import;
using VL.Skia;

namespace VL.ImGui.CrossPlatform;

/// <summary>
/// Passes an ImGui region's Layer on and gives the region vector fonts where VL.ImGui finds none (macOS and Linux:
/// VL.ImGui's lookup by name is Windows only and falls back to a 13 px bitmap font). Put it after the region's Layer
/// output; the region's Fonts pin then works on every system, at the display's scale. Nothing changes on Windows,
/// except for families registered by Font File (Cross-Platform).
/// </summary>
[ProcessNode(Name = "FontSwap")]
public sealed class FontSwap
{
    /// <param name="input">The ImGui region's Layer (or a Group with it).</param>
    /// <returns>The same layer.</returns>
    public ILayer? Update(ILayer? input)
    {
        ImGuiFontSwap.Check(input);
        return input;
    }
}

/// <summary>
/// A font file for ImGui and Skia on every system: ImGui regions behind FontSwap (or a library that calls
/// ImGuiFontSwap.Check for them) use it for FontConfigs of its Family Name, and Typeface is the same font for Skia text. Use
/// it for fonts that come with the patch; system fonts by name need no file.
/// </summary>
[ProcessNode(Name = "FontFile (Cross-Platform)")]
public sealed class FontFile : IDisposable
{
    readonly ILogger _logger;
    string _family = "", _path = "";
    SKTypeface? _typeface;
    bool _warned;

    public FontFile(NodeContext nodeContext)
    {
        _logger = nodeContext.AppHost.LoggerFactory.CreateLogger<FontFile>();
    }

    /// <param name="familyName">The family name FontConfigs use for it.</param>
    /// <param name="path">The font file (.ttf, .otf, .ttc).</param>
    /// <returns>The font as a Skia typeface, or null when the file cannot be read.</returns>
    public SKTypeface? Update(string familyName = "", string path = "")
    {
        familyName ??= "";
        path ??= "";
        if (familyName == _family && path == _path)
            return _typeface;
        Unregister();
        (_family, _path) = (familyName, path);
        _typeface?.Dispose();
        _typeface = null;
        _warned = false;
        if (path.Length == 0)
            return null;
        try
        {
            _typeface = File.Exists(path) ? SKTypeface.FromFile(path) : null;
        }
        catch (Exception)
        {
            _typeface = null;
        }
        if (_typeface is null)
        {
            if (!_warned)
            {
                _warned = true;
                _logger.LogWarning("FontFile (Cross-Platform): cannot read {Path}; {Family} comes from the system's fonts", path, familyName);
            }
            return null;
        }
        if (familyName.Length > 0)
            FontRegistry.Set(familyName, path);
        return _typeface;
    }

    void Unregister()
    {
        if (_family.Length > 0 && _path.Length > 0)
            FontRegistry.Remove(_family, _path);
    }

    public void Dispose()
    {
        Unregister();
        _typeface?.Dispose();
        _typeface = null;
    }
}
