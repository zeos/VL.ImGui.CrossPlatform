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
    string _family = "", _path = "", _registered = "";
    SKTypeface? _typeface;
    bool _warned;

    public FontFile(NodeContext nodeContext)
    {
        _logger = nodeContext.AppHost.LoggerFactory.CreateLogger<FontFile>();
    }

    /// <param name="familyName">The family name FontConfigs use for it.</param>
    /// <param name="path">The font file (.ttf, .otf, .ttc). A relative path in a Path IOBox is relative to the patch in
    /// the editor and to the app's folder in an export: put the file there.</param>
    /// <returns>The font as a Skia typeface, or null when the file cannot be read.</returns>
    public SKTypeface? Update(string familyName = "", VL.Lib.IO.Path? path = null)
    {
        familyName ??= "";
        return Update(familyName, path?.ToString() ?? "");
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
