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
/// A font file for ImGui and Skia on every system. Font Config goes to the ImGui region's Fonts pin (as FontConfig's
/// output would, without FontConfig's list of installed fonts, which does not know the file's family); FontConfigs of
/// the same Family Name use the file too. ImGui regions behind FontSwap (or a renderer that calls ImGuiFontSwap.Check)
/// get it. Typeface is the same font for Skia text. Use it for fonts that come with the patch; system fonts by name
/// need no file.
/// </summary>
[ProcessNode(Name = "FontFile (Cross-Platform)")]
public sealed class FontFile : IDisposable
{
    readonly ILogger _logger;
    string _family = "", _path = "", _registered = "";
    SKTypeface? _typeface;
    bool _warned;
    VL.ImGui.FontConfig? _config;

    public FontFile(NodeContext nodeContext)
    {
        _logger = nodeContext.AppHost.LoggerFactory.CreateLogger<FontFile>();
    }

    /// <param name="typeface">The font as a Skia typeface, or null when the file cannot be read.</param>
    /// <param name="fontConfig">The ImGui font of this file at Size, for the ImGui region's Fonts pin.</param>
    /// <param name="familyName">The family name of the font (FontConfigs of this name use the file too).</param>
    /// <param name="path">The font file (.ttf, .otf, .ttc). A relative path is relative to the patch in the editor and to
    /// the app's folder in an export: put the file in a Fonts folder next to the patch, exports take it along.</param>
    /// <param name="size">The ImGui font size, as FontConfig's.</param>
    /// <param name="fontStyle">The style asked for; a file has one style, so this matters for the name lookup only.</param>
    /// <param name="glyphRange">The characters the ImGui font has, as FontConfig's.</param>
    public void Update(out SKTypeface? typeface, out VL.ImGui.FontConfig? fontConfig, string familyName = "",
        VL.Lib.IO.Path? path = null, float size = 0.16f, VL.Lib.Text.FontStyle fontStyle = VL.Lib.Text.FontStyle.Regular,
        VL.ImGui.GlyphRange glyphRange = VL.ImGui.GlyphRange.Default)
    {
        familyName ??= "";
        typeface = Update(familyName, path?.ToString() ?? "");
        // Created in code: the FontList value for the file's family needs no entry in the list of installed fonts
        if (_config is null || _config.FamilyName.Value != familyName || _config.Size != size || _config.FontStyle != fontStyle
            || _config.GlyphRange != glyphRange)
            _config = new VL.ImGui.FontConfig(new VL.Lib.Text.FontList(familyName), fontStyle, size, GlyphRange: glyphRange);
        fontConfig = familyName.Length > 0 ? _config : null;
    }

    internal SKTypeface? Update(string familyName, string path)
    {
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
            // A path typed on Windows ("Fonts\Inter.ttf") works on macOS and Linux too; a relative one that is not there
            // (an export: the working directory is not the app's) is looked up next to the app
            var file = Path.DirectorySeparatorChar == '/' ? path.Replace('\\', '/') : path;
            if (!File.Exists(file) && !Path.IsPathRooted(file))
                file = Path.Combine(AppContext.BaseDirectory, file);
            _typeface = File.Exists(file) ? SKTypeface.FromFile(file) : null;
            path = file;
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
                if (ImGuiFontSwap.s_log)
                    System.Console.Write($"VL.ImGui.CrossPlatform: FontFile (Cross-Platform) cannot read {path}; {familyName} comes from the system's fonts{Environment.NewLine}");
            }
            return null;
        }
        if (familyName.Length > 0)
        {
            FontRegistry.Set(familyName, path);
            _registered = path;
        }
        _logger.LogInformation("FontFile (Cross-Platform): {Family} from {Path}", familyName, path);
        if (ImGuiFontSwap.s_log)
            System.Console.Write($"VL.ImGui.CrossPlatform: FontFile (Cross-Platform): {familyName} from {path}{Environment.NewLine}");
        return _typeface;
    }

    void Unregister()
    {
        if (_family.Length > 0 && _registered.Length > 0)
            FontRegistry.Remove(_family, _registered);
        _registered = "";
    }

    public void Dispose()
    {
        Unregister();
        _typeface?.Dispose();
        _typeface = null;
    }
}
