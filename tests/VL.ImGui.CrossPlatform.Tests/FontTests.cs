using ImGuiNET;
using SkiaSharp;
using VL.ImGui;
using VL.ImGui.Widgets;
using VL.ImGui.CrossPlatform;
using VL.Lib.Collections;
using VL.Lib.Text;
using VL.Skia;
using Xunit.Abstractions;

namespace VL.ImGui.CrossPlatform.Tests;

[Collection("Fonts")]
public class FontTests(ITestOutputHelper output)
{
    static readonly string s_arial = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");

    [Fact]
    public void Windows_names_map_to_their_counterparts_first()
    {
        var segoe = FontLookup.Candidates("Segoe UI").ToList();
        // Inter first: the system's or the bundled one, the same UI on every Mac and Linux
        Assert.Equal("Inter", segoe[0]);
        var bundled = FontLookup.Bundled();
        Assert.NotNull(bundled);
        Assert.True(bundled!.Length > 100_000);
        Assert.Equal([0, 1, 0, 0], bundled[..4]); // a TrueType font
        Assert.Equal("Helvetica Neue", segoe[1]);
        Assert.Contains("DejaVu Sans", segoe);
        Assert.Equal("Segoe UI", segoe[^2]);
        Assert.Equal("sans-serif", segoe[^1]);
        Assert.Equal("Menlo", FontLookup.Candidates("Consolas").First());
        Assert.Equal("Arial", FontLookup.Candidates("arial").First()); // case does not matter
        // No family: VL.ImGui's default, Segoe UI
        Assert.Equal(segoe, FontLookup.Candidates(null).ToList());
        // Unknown names are asked for as they are, then sans-serif
        Assert.Equal(["My Font", "sans-serif"], FontLookup.Candidates("My Font").ToList());
    }

    [Fact]
    public void A_registered_file_comes_before_the_system_and_a_change_counts()
    {
        FontRegistry.Clear();
        try
        {
            var version = FontRegistry.Version;
            FontRegistry.Set("Patch Font", s_arial);
            Assert.True(FontRegistry.Version > version);
            var bytes = FontLookup.Find("patch font", FontStyle.Regular, out var index, out var source);
            Assert.NotNull(bytes);
            Assert.Equal(s_arial, source);
            Assert.Equal(0, index);
            version = FontRegistry.Version;
            FontRegistry.Set("Patch Font", s_arial); // the same: no change
            Assert.Equal(version, FontRegistry.Version);
            FontRegistry.Remove("Patch Font", "other.ttf"); // not its file: stays
            Assert.True(FontRegistry.TryGet("Patch Font", out _));
            FontRegistry.Remove("Patch Font", s_arial);
            Assert.False(FontRegistry.TryGet("Patch Font", out _));
            Assert.True(FontRegistry.Version > version);
        }
        finally
        {
            FontRegistry.Clear();
        }
    }

    [Fact]
    public void A_missing_file_gives_no_bytes_and_does_not_throw()
    {
        FontRegistry.Clear();
        try
        {
            FontRegistry.Set("Missing", "C:/no/such/font.ttf");
            Assert.Null(FontLookup.Find("Missing", FontStyle.Regular, out _, out _));
            Assert.Null(FontRegistry.Bytes("C:/no/such/font.ttf"));
        }
        finally
        {
            FontRegistry.Clear();
        }
    }

    [Fact]
    public void System_fonts_are_found_through_skia()
    {
        // Windows here: Arial is installed, a made-up name is not taken for the default face
        Assert.NotNull(FontLookup.Find("Arial", FontStyle.Regular, out _, out var source));
        output.WriteLine($"Arial from {source}");
        Assert.Null(FontLookup.Find("No Such Family 1234", FontStyle.Regular, out _, out var fallback) is { } b && fallback == "No Such Family 1234" ? b : null);
    }

    /// <summary>
    /// A region asking for a family registered by Font File gets its atlas built from that file at Size x its DIP
    /// factor, in the font paint VL.ImGui.Skia draws with, once; the region draws text with it. (On Windows VL.ImGui
    /// resolves names itself, so only a registered family makes the swap act here; on macOS and Linux it also acts on
    /// the bitmap font fallback.)
    /// </summary>
    [Fact]
    public void A_region_gets_its_registered_font()
    {
        FontRegistry.Clear();
        var previous = ImGuiNET.ImGui.GetCurrentContext();
        var region = new ToSkiaLayer();
        ImGuiNET.ImGui.SetCurrentContext(previous);
        try
        {
            FontRegistry.Set("Patch Font", s_arial);
            var fonts = Spread.Create<FontConfig?>(new FontConfig(new FontList("Patch Font"), Size: 0.2f));
            var widget = new ImmediateModeWidget { Updator = _ => ImGuiNET.ImGui.Text("Hello") };
            using var surface = SKSurface.Create(new SKImageInfo(400, 200));
            var caller = CallerInfo.InRenderer(400, 200, surface.Canvas, context: null!);
            region.Render(caller);
            region.Update(widget, false, fonts, false, null);

            Assert.Equal(1, ImGuiFontSwap.Swap(region));
            Assert.Equal(0, ImGuiFontSwap.Swap(region)); // once
            var accessors = ImGuiFontSwap.Accessors.For(typeof(ToSkiaLayer))!;
            var io = accessors.Io(region);
            var scaling = accessors.FontScaling(region);
            output.WriteLine($"{io.Fonts.Fonts.Size} font(s), {io.Fonts.Fonts[0].GetDebugName()}, {io.Fonts.Fonts[0].FontSize} px at DIP {scaling}");
            Assert.Equal(20 * scaling, io.Fonts.Fonts[0].FontSize, 2);

            region.Update(widget, false, fonts, false, null);
            surface.Canvas.Clear(SKColors.Black);
            region.Render(caller.WithTransformation(SKMatrix.CreateScale(1 / ImGuiConversion.FromImGuiScaling, 1 / ImGuiConversion.FromImGuiScaling)));
            using var pixmap = surface.PeekPixels();
            var lit = 0;
            for (var y = 0; y < 200; y++)
                for (var x = 0; x < 400; x++)
                    if (pixmap.GetPixelColor(x, y).Red > 128)
                        lit++;
            output.WriteLine($"lit pixels {lit}");
            Assert.True(lit > 30, $"{lit} lit pixels");
        }
        finally
        {
            FontRegistry.Clear();
            region.Dispose();
        }
    }
}
