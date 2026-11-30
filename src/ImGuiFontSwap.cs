using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using ImGuiNET;
using SkiaSharp;
using VL.Lib.Collections;
using VL.Lib.Text;
using VL.Skia;

namespace VL.ImGui.CrossPlatform;

/// <summary>
/// Vector fonts for VL.ImGui's Skia region where VL.ImGui finds none. VL.ImGui resolves the region's FontConfigs by
/// family name through DirectWrite, which exists on Windows only; on macOS and Linux it falls back to ImGui's built-in
/// 13 px bitmap font (ProggyClean), not scaled with the display. This builds the region's font atlas again from the
/// same FontConfigs (family, style, size x the region's DIP factor), with files registered by Font File
/// (Cross-Platform) or the system's fonts (<see cref="FontLookup"/>), and updates the region's font paint as VL.ImGui
/// does. VL.ImGui's files stay as they are: this works on the region object at run time, between its frames.
/// <para>
/// Off on Windows (VL.ImGui finds the fonts itself) unless a Font File (Cross-Platform) is registered for a family the
/// region asks for. A frame costs a few field reads; the atlas is built again only when the region's fonts change (its
/// Fonts pin, a new region) or a registration does. Main thread, after the region's Update (not while it draws).
/// </para>
/// </summary>
public static class ImGuiFontSwap
{
    sealed class Regions
    {
        public object[] Found = [];
        public long Walked;
    }

    static readonly ConditionalWeakTable<ILayer, Regions> s_roots = new();
    static readonly ConditionalWeakTable<object, RegionState> s_states = new();
    static readonly long s_rewalk = System.Diagnostics.Stopwatch.Frequency; // a layer tree is walked again once a second

    /// <summary>
    /// Finds the ImGui regions in <paramref name="root"/> (the region's Layer output, or a Group with it) and gives
    /// each the fonts it asks for when VL.ImGui fell back to its bitmap font. Call once per frame on the main thread,
    /// after the region's Update. VL.Skia.Renderer.CrossPlatform's renderers call it for their layer by name, with this
    /// signature.
    /// </summary>
    public static void Check(ILayer? root) => Swap(root);

    /// <summary>
    /// <see cref="Check"/>, returning how many regions had their fonts built again (0 most frames), e.g. to log the fonts.
    /// </summary>
    /// <summary>VL_IMGUI_CROSSPLATFORM_LOG=1: each rebuild of a region's fonts on the console (which fonts, from which file).</summary>
    internal static readonly bool s_log = Environment.GetEnvironmentVariable("VL_IMGUI_CROSSPLATFORM_LOG") == "1";

    public static int Swap(ILayer? root)
    {
        if (root is null)
            return 0;
        var regions = s_roots.GetValue(root, static _ => new Regions());
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (regions.Walked == 0 || now - regions.Walked > s_rewalk)
        {
            regions.Walked = now;
            var found = new List<object>();
            Walk(root, found, 0);
            regions.Found = found.Count == regions.Found.Length && found.SequenceEqual(regions.Found) ? regions.Found : found.ToArray();
        }
        var rebuilt = 0;
        foreach (var region in regions.Found)
        {
            var state = s_states.GetValue(region, static r => new RegionState(r));
            if (state.Check())
            {
                rebuilt++;
                if (s_log)
                    System.Console.Write($"VL.ImGui.CrossPlatform: ImGui fonts built again: {state.FontNames()}{Environment.NewLine}");
            }
        }
        return rebuilt;
    }

    /// <summary>The regions' layers: ToSkiaLayer (and ToSkiaLayerVersion1) in any layer that holds layers.</summary>
    static void Walk(object? layer, List<object> found, int depth)
    {
        if (layer is null || depth > 8)
            return;
        if (Accessors.For(layer.GetType()) is not null)
        {
            if (!found.Contains(layer))
                found.Add(layer);
            return;
        }
        for (var type = layer.GetType(); type != null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                object? value;
                try
                {
                    value = field.GetValue(layer);
                }
                catch (Exception)
                {
                    continue;
                }
                if (value is ILayer inner && !ReferenceEquals(inner, layer))
                    Walk(inner, found, depth + 1);
                else if (value is IEnumerable<ILayer> layers && value is not string)
                {
                    foreach (var item in layers)
                        if (item is not null && !ReferenceEquals(item, layer))
                            Walk(item, found, depth + 1);
                }
            }
        }
    }

    /// <summary>Compiled field reads of a region type: VL.ImGui.Skia's private state, found by name once.</summary>
    internal sealed class Accessors
    {
        public required Func<object, ImGuiIOPtr> Io;
        public required Func<object, Context> Context;
        public required Func<object, float> FontScaling;
        public required Func<object, Spread<FontConfig?>> Fonts;
        public required Func<object, bool> Disposed;

        static readonly Dictionary<Type, Accessors?> s_types = new();

        public static Accessors? For(Type type)
        {
            if (s_types.TryGetValue(type, out var accessors))
                return accessors;
            accessors = type == typeof(ToSkiaLayer) || type.FullName == "VL.ImGui.ToSkiaLayerVersion1" ? Make(type) : null;
            s_types[type] = accessors;
            return accessors;
        }

        static Accessors? Make(Type type)
        {
            try
            {
                return new Accessors
                {
                    Io = Getter<ImGuiIOPtr>(type, "_io"),
                    Context = Getter<Context>(type, "_context"),
                    FontScaling = Getter<float>(type, "_fontScaling"),
                    Fonts = Getter<Spread<FontConfig?>>(type, "_fonts"),
                    Disposed = Getter<bool>(type, "_disposed"),
                };
            }
            catch (Exception)
            {
                return null; // another VL.ImGui.Skia: the region keeps VL.ImGui's fonts
            }
        }

        static Func<object, T> Getter<T>(Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException(type.FullName, name);
            var instance = Expression.Parameter(typeof(object));
            Expression read = Expression.Field(Expression.Convert(instance, type), field);
            if (read.Type != typeof(T))
                read = Expression.Convert(read, typeof(T));
            return Expression.Lambda<Func<object, T>>(read, instance).Compile();
        }
    }

    /// <summary>VL.ImGui's named fonts of a context (Context.Fonts, internal), which its Font nodes look up.</summary>
    static readonly FieldInfo? s_contextFonts = typeof(Context).GetField("Fonts", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    /// <summary>FontConfig.CustomGlyphRangePtr (internal): its custom glyph ranges for ImGui.</summary>
    static readonly PropertyInfo? s_customRanges = typeof(FontConfig).GetProperty("CustomGlyphRangePtr", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    sealed unsafe class RegionState(object region)
    {
        readonly Accessors _accessors = Accessors.For(region.GetType())!;
        nint _font;
        float _fontSize;
        int _fontCount = -1;
        int _registryVersion = -1;
        Spread<FontConfig?>? _configs;

        /// <summary>The debug names of the region's fonts (file or family, then the FontConfig), comma separated.</summary>
        public string FontNames()
        {
            var fonts = _accessors.Io(region).Fonts.Fonts;
            var names = new string[fonts.Size];
            for (var i = 0; i < fonts.Size; i++)
                names[i] = $"{fonts[i].GetDebugName()} {fonts[i].FontSize:0.#} px";
            return string.Join(", ", names);
        }

        /// <summary>True when the fonts were built again this frame.</summary>
        public bool Check()
        {
            if (_accessors.Disposed(region))
                return false;
            var io = _accessors.Io(region);
            var fonts = io.Fonts.Fonts;
            var count = fonts.Size;
            var font = count > 0 ? (nint)fonts[0].NativePtr : 0;
            var size = count > 0 ? fonts[0].FontSize : 0;
            var configs = _accessors.Fonts(region);
            if (font == _font && size == _fontSize && count == _fontCount && FontRegistry.Version == _registryVersion
                && ReferenceEquals(configs, _configs))
                return false;
            (_font, _fontSize, _fontCount, _registryVersion, _configs) = (font, size, count, FontRegistry.Version, configs);

            if (!NeedsFonts(fonts, configs))
                return false;
            var any = Build(io, configs);
            // What the atlas holds now, built or back to the built-in font: not looked at again until it changes
            var built = io.Fonts.Fonts;
            (_font, _fontSize, _fontCount) = (built.Size > 0 ? (nint)built[0].NativePtr : 0, built.Size > 0 ? built[0].FontSize : 0, built.Size);
            return any;
        }

        /// <summary>
        /// Off Windows: VL.ImGui fell back to the built-in font (one font, ProggyClean). On Windows only when the region
        /// asks for a family registered by Font File (Cross-Platform).
        /// </summary>
        static bool NeedsFonts(ImVector<ImFontPtr> fonts, Spread<FontConfig?> configs)
        {
            if (OperatingSystem.IsWindows())
            {
                foreach (var config in configs)
                    if (config is not null && FontRegistry.TryGet(config.FamilyName.Value ?? "", out _))
                        return true;
                return false;
            }
            return fonts.Size == 1 && fonts[0].GetDebugName().StartsWith("ProggyClean", StringComparison.Ordinal)
                || HasRegistered(configs);
        }

        static bool HasRegistered(Spread<FontConfig?> configs)
        {
            foreach (var config in configs)
                if (config is not null && FontRegistry.TryGet(config.FamilyName.Value ?? "", out _))
                    return true;
            return false;
        }

        bool Build(ImGuiIOPtr io, Spread<FontConfig?> configs)
        {
            var scaling = _accessors.FontScaling(region);
            if (!(scaling > 0))
                scaling = 1;
            var context = _accessors.Context(region);
            using var _ = context.MakeCurrent();
            var atlas = io.Fonts;
            var texture = atlas.TexID;
            if (texture == IntPtr.Zero || GCHandle.FromIntPtr(texture).Target is not SKPaint paint)
                return false; // not VL.ImGui.Skia's font paint: leave the region as it is
            var named = s_contextFonts?.GetValue(context) as Dictionary<string, ImFontPtr>;

            atlas.Clear();
            named?.Clear();
            var any = false;
            if (configs.IsEmpty)
                any = Add(atlas, null, scaling, named);
            else
            {
                foreach (var config in configs)
                    any |= Add(atlas, config, scaling, named);
            }
            if (!any || !atlas.Build())
            {
                // As VL.ImGui has it without fonts: the built-in one
                atlas.Clear();
                named?.Clear();
                atlas.AddFontDefault();
                atlas.Build();
            }
            SetPaint(atlas, paint);
            atlas.TexID = texture;
            io.FontGlobalScale = 1;
            return any;
        }

        static bool Add(ImFontAtlasPtr atlas, FontConfig? config, float scaling, Dictionary<string, ImFontPtr>? named)
        {
            var family = config?.FamilyName.Value;
            var style = config?.FontStyle ?? FontStyle.Regular;
            var bytes = FontLookup.Find(family, style, out var index, out var source);
            if (bytes is null)
                return false;
            var size = Math.Clamp((config?.Size ?? 0.16f) * 100 /* hecto pixel */ * scaling, 1, short.MaxValue);
            // The atlas owns the data and frees it with ImGui's allocator
            var data = ImGuiNative.igMemAlloc((uint)bytes.Length);
            Marshal.Copy(bytes, 0, (IntPtr)data, bytes.Length);
            var native = ImGuiNative.ImFontConfig_ImFontConfig();
            try
            {
                native->FontDataOwnedByAtlas = 1;
                native->FontNo = index;
                native->SizePixels = size;
                native->OversampleH = 2;
                native->OversampleV = 1;
                native->PixelSnapH = 1;
                native->RasterizerMultiply = 1;
                native->RasterizerDensity = 1;
                var name = config?.ToString() ?? family ?? FontLookup.DefaultFamily;
                // The requested font and the file or family it came from, for logs (ImGui keeps 39 bytes)
                if (!string.IsNullOrEmpty(source))
                    name = $"{Path.GetFileNameWithoutExtension(source)}: {name}";
                var nameBytes = Encoding.UTF8.GetBytes(name);
                var length = Math.Min(nameBytes.Length, 39);
                for (var i = 0; i < length; i++)
                    native->Name[i] = nameBytes[i];
                native->Name[length] = 0;
                var ranges = config is null ? IntPtr.Zero : GlyphRanges(atlas, config);
                var font = atlas.AddFontFromMemoryTTF((IntPtr)data, bytes.Length, size, native, ranges);
                if (font.NativePtr == null)
                    return false;
                if (config is not null && named is not null)
                    named[config.Name] = font;
                return true;
            }
            finally
            {
                ImGuiNative.ImFontConfig_destroy(native);
            }
        }

        static IntPtr GlyphRanges(ImFontAtlasPtr atlas, FontConfig config)
        {
            if (s_customRanges?.GetValue(config) is IntPtr custom && custom != IntPtr.Zero)
                return custom;
            return config.GlyphRange.ToString() switch
            {
                "ChineseFull" => atlas.GetGlyphRangesChineseFull(),
                "ChineseSimplifiedCommon" => atlas.GetGlyphRangesChineseSimplifiedCommon(),
                "Cyrillic" => atlas.GetGlyphRangesCyrillic(),
                "Greek" => atlas.GetGlyphRangesGreek(),
                "Japanese" => atlas.GetGlyphRangesJapanese(),
                "Korean" => atlas.GetGlyphRangesKorean(),
                "Thai" => atlas.GetGlyphRangesThai(),
                "Vietnamese" => atlas.GetGlyphRangesVietnamese(),
                _ => atlas.GetGlyphRangesDefault(),
            };
        }

        /// <summary>The atlas' Alpha8 texture as the shader of the region's font paint, as ToSkiaLayer builds it.</summary>
        static void SetPaint(ImFontAtlasPtr atlas, SKPaint paint)
        {
            atlas.GetTexDataAsAlpha8(out IntPtr pixels, out var width, out var height);
            var info = new SKImageInfo(width, height, SKColorType.Alpha8);
            using var pixmap = new SKPixmap(info, pixels, info.RowBytes);
            using var image = SKImage.FromPixelCopy(pixmap);
            paint.Shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, SKMatrix.CreateScale(1f / width, 1f / height));
            paint.Color = SKColors.White;
        }
    }
}
