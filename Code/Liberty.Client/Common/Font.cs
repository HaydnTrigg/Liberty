using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public static class Font
{
    public abstract class String
    {
        public abstract void AddRef();

        public abstract void Release();

        public abstract void SetFont(IFont? font);

        public abstract IFont? GetFont();

        public abstract string? GetText();

        public abstract void SetText(string? text);

        public abstract TextSize GetSize();

        public abstract void SetShadowColor(in Rgba color);

        public abstract void SetShadow(bool shadow);

        public abstract void Draw(global::System.ReadOnlySpan<float> position, float leftCutoff, float rightCutoff);
    }

    public abstract class NumberString : Font.String
    {
        public abstract void Print(string text);
    }

    public static Font.String CreateString()
    {
        return new RenderedString();
    }

    public static ScreenPoint SizeToScreen(float width, float height, float distance)
    {
        float depth = global::System.MathF.Abs(distance);
        if (depth < 0.001f)
        {
            depth = 1.0f;
        }

        float scale = WindowManager.Camera.NearClip / depth;
        ScreenPoint size = default;
        size.X = WindowManager.Camera.PixelsPerUnitX / WindowManager.Camera.NearClip * scale * width;
        size.Y = -(WindowManager.Camera.PixelsPerUnitY / WindowManager.Camera.NearClip * scale * height);
        return size;
    }

    public static ScreenPoint ToScreen(in Vector point)
    {
        ScreenPoint screen = default;
        float depth = 0.0f;
        if (!WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref depth, point))
        {
            screen.X = 0;
            screen.Y = 0;
        }

        return screen;
    }

    public static void SetColor(in Rgba color)
    {
        s_textColor = color;
    }

    public static IFont RequireFont(string nickname)
    {
        return FindFont(nickname) ?? throw new InvalidOperationException($"There is no font named {nickname}.");
    }

    public static IFont? FindFont(string? nickname)
    {
        foreach (GdiFont font in s_fonts)
        {
            if (string.Equals(font.GetNickname(), nickname, StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }
        }

        return null;
    }

    public static void ReadFile(string? file, global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, fileSystem);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("TrueType"))
            {
                continue;
            }

            string nickname = "";
            string face = "";
            float fixedHeight = 0.0f;
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    nickname = ini.GetValueString() ?? "";
                }
                else if (ini.IsValue("font"))
                {
                    face = ini.GetValueString(0) ?? "";
                }
                else if (ini.IsValue("fixed_height"))
                {
                    fixedHeight = ini.GetValueFloat(0);
                }
            }

            GdiFont newFont = new();
            s_fonts.Add(newFont);
            newFont.SetNickname(nickname);

            Description description = new Description();
            description.Face = face;
            description.FixedHeight = fixedHeight;
            if (!newFont.Init(description))
            {
                GameLog.Error($"failed to create FONT font {nickname}");
            }
        }
    }

    public static void Shutdown()
    {
        s_bitmap.Release();
        foreach (GdiFont font in s_fonts)
        {
            font.Delete();
        }

        s_fonts.Clear();
        s_tilePool.Clear();
        ResetNumberGlyphs();
        QuadCache.Clear();
    }

    public static void Flush()
    {
        OpenGl.PushProjection();
        OpenGl.OrthoScreen();

        global::Liberty.Graphics.StateValue magnificationFilter, minificationFilter;
        RenderHost.Pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, out magnificationFilter);
        RenderHost.Pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, out minificationFilter);
        RenderHost.Pipeline.SetMagnificationFilter(0, global::Liberty.Graphics.TextureFilter.Point);
        RenderHost.Pipeline.SetMinificationFilter(0, global::Liberty.Graphics.TextureFilter.Point);

        global::Liberty.Graphics.ScopedRenderState depthFunctionState = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.Always);
        global::Liberty.Graphics.ScopedRenderState depthWriteState = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
        QuadCache.Flush(RenderHost.Pipeline, s_quadGroup);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, magnificationFilter);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, minificationFilter);
        OpenGl.PopProjection();

        depthWriteState.Dispose();
        depthFunctionState.Dispose();
    }

    public static void Reset()
    {
        if (++s_generation == 0)
        {
            s_generation = 1;
        }

        ResetNumberGlyphs();
        s_bitmap.Release();
        s_bitmap.Init();
    }

    public static void CensusFonts(CensusWriter census)
    {
        census.Section("client.font");
        int index = 0;
        foreach (GdiFont font in s_fonts)
        {
            using CensusScope scope = new(census, $"font[{index++}]");
            census.Text("nickname", font.Nickname);
            census.Text("name", font.Name);
            census.Text("face", font.Face);
            census.Real("fixed_height", font.FixedHeight);
        }
        using CensusScope countScope = new(census, "font");
        census.Integer("count", index);
    }

    internal const string NumberChars = "-.0123456789MK%/";
    internal const int NumberCharCount = 17;
    internal const uint BitmapSize = 256;
    internal static readonly Rgba s_shadowColor = new(8, 8, 8, 255);

    private const int BitmapRgbCompression = 0;
    private const int DibRgbColors = 0;
    private const int TextAlignLeft = 0;
    private const int TextAlignTop = 0;
    private const int BlackColor = 0x000000;
    private const int WhiteColor = 0xFFFFFF;
    private const int TransparentBackground = 1;
    private const int OpaqueTextBackground = 2;
    private const int FontWeightBold = 700;
    private const int FontWeightNormal = 400;
    private const int DefaultCharacterSet = 1;
    private const int TrueTypeOutputPrecision = 4;
    private const int DefaultClipPrecision = 0;
    private const int AntialiasedQuality = 4;
    private const int DefaultPitch = 0;
    private const int AnyFontFamily = 0;

    internal static int s_generation = 1;
    internal static Rgba s_textColor = new();
    internal static QuadGroup s_quadGroup = new("font");

    internal static uint QuadColor(in Rgba color)
    {
        return (uint)(s_textColor.A << 24 | color.R << 16 | color.G << 8 | color.B);
    }

    internal static uint NextPowerOfTwo(uint value)
    {
        if ((value & (value - 1)) == 0)
        {
            return value;
        }

        uint power = value > 64 ? 128u : 1u;
        while (power < value)
        {
            power <<= 1;
        }

        return power;
    }

    public class TextBitmap
    {
        public void Init()
        {
            Width = BitmapSize;
            Height = BitmapSize;
            Bits = new ushort[Width * Height];
            Format = default;
            Format.bmiHeader.biSize = (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Interop.Gdi.BitmapInfoHeader>();
            Format.bmiHeader.biBitCount = 16;
            Format.bmiHeader.biPlanes = 1;
            Format.bmiHeader.biCompression = BitmapRgbCompression;
            Format.bmiHeader.biSizeImage = Width * Height * sizeof(ushort);
            Format.bmiHeader.biWidth = (int)Width;
            Format.bmiHeader.biHeight = -(int)Height;

            nint screenContext = global::Liberty.Platform.Interop.Gdi.GetDC(0);
            DeviceContext = global::Liberty.Platform.Interop.Gdi.CreateCompatibleDC(screenContext);
            BitmapHandle = global::Liberty.Platform.Interop.Gdi.CreateCompatibleBitmap(screenContext, (int)Width, (int)Height);
            global::Liberty.Platform.Interop.Gdi.GetDibBits(DeviceContext, BitmapHandle, 0, 1, ref Format, DibRgbColors);
            global::Liberty.Platform.Interop.Gdi.ReleaseDC(0, screenContext);

            PreviousBitmap = global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, BitmapHandle);
            global::Liberty.Platform.Interop.Gdi.SetTextAlign(DeviceContext, TextAlignLeft | TextAlignTop);
            global::Liberty.Platform.Interop.Gdi.SetBkColor(DeviceContext, BlackColor);
            global::Liberty.Platform.Interop.Gdi.SetBkMode(DeviceContext, TransparentBackground);
            global::Liberty.Platform.Interop.Gdi.SetTextColor(DeviceContext, WhiteColor);
        }

        public void Release()
        {
            Bits = null;
            Format = default;
            global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, PreviousBitmap);
            global::Liberty.Platform.Interop.Gdi.DeleteObject(BitmapHandle);
            global::Liberty.Platform.Interop.Gdi.DeleteDC(DeviceContext);
        }

        public nint BitmapHandle;
        public nint PreviousBitmap;
        [AllowNull]
        public ushort[] Bits { get => field ?? throw new InvalidOperationException("There is no text bitmap."); private set; }
        public global::Liberty.Platform.Interop.Gdi.BitmapInfo Format;
        public nint DeviceContext;
        public uint Width;
        public uint Height;
    }

    internal static TextBitmap s_bitmap = new();

    public class TextureTile
    {
        public uint TotalWidth()
        {
            uint total = 0;
            for (TextureTile? tile = this; tile != null; tile = tile._nextInRow)
            {
                total += tile.Width;
            }

            return total;
        }

        public uint TotalHeight()
        {
            uint total = 0;
            for (TextureTile? tile = this; tile != null; tile = tile._firstOfNextRow)
            {
                total += tile.Height;
            }

            return total;
        }

        public uint Handle = 0;
        public uint Width = 0;
        public uint Height = 0;
        public uint TextHeight = 0;
        public uint TextX = 0;
        public uint TextY = 0;
        public uint UsedWidth = 0;
        public uint UsedHeight = 0;
        internal TextureTile? _nextInRow;
        internal TextureTile? _firstOfNextRow;
    }

    public class TilePool
    {
        internal TextureTile? Get(uint width, uint height)
        {
            for (int freeIndex = 0; freeIndex < _free.Count; freeIndex++)
            {
                TextureTile candidate = _free[freeIndex];
                if (candidate.Width >= width && candidate.Height >= height)
                {
                    _free.RemoveAt(freeIndex);
                    return candidate;
                }
            }

            TextureTile tile = new TextureTile();
            PixelFormatId format = new PixelFormatId(16, 5, 5, 5, 1);
            tile.Width = NextPowerOfTwo(width);
            tile.Height = NextPowerOfTwo(height);
            if (RenderHost.Pipeline.CreateTexture((int)tile.Width, (int)tile.Height, format.Format, 1, out tile.Handle) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                GameLog.Warning("TilePool: failed to create texture");
                return null;
            }

            return tile;
        }

        internal void Release(TextureTile? grid)
        {
            TextureTile? row = grid;
            while (row != null)
            {
                TextureTile? tile = row;
                row = row._firstOfNextRow;
                while (tile != null)
                {
                    TextureTile freed = tile;
                    tile = tile._nextInRow;
                    freed._firstOfNextRow = null;
                    freed._nextInRow = null;
                    _free.Add(freed);
                }
            }
        }

        public void Clear()
        {
            foreach (TextureTile tile in _free)
            {
                if (RenderHost.Started)
                {
                    RenderHost.Pipeline.DestroyTexture(tile.Handle);
                }
            }

            _free.Clear();
        }

        internal List<TextureTile> _free = [];
    }

    internal static TilePool s_tilePool = new();

    public class ScopedSelectObject : global::System.IDisposable
    {
        public ScopedSelectObject(nint deviceContext, nint @object)
        {
            this.DeviceContext = deviceContext;
            Previous = global::Liberty.Platform.Interop.Gdi.SelectObject(deviceContext, @object);
        }

        protected virtual void Destruct()
        {
            global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, Previous);
        }

        public void Delete() => Destruct();

        public void Dispose() => Delete();

        public nint DeviceContext;
        public nint Previous;
    }

    public class RenderedString : Font.String
    {
        public RenderedString()
        {
            SetShadowColor(s_shadowColor);
        }

        protected virtual void Destruct()
        {
            ReleaseTextures();
            Text.Destroy();
        }

        public void Delete() => Destruct();

        public override void AddRef()
        {
            ++ReferenceCount;
        }

        public override void Release()
        {
            int result = --ReferenceCount;
            if (result <= 0)
            {
                Delete();
            }
        }

        public override void SetFont(IFont? font)
        {
            if (Font != font)
            {
                ReleaseTextures();
                SizeGeneration = 0;
                Font = font;
            }
        }

        public override IFont? GetFont()
        {
            return Font;
        }

        public override string? GetText()
        {
            return Text.Value;
        }

        public override void SetText(string? text)
        {
            if (Text.NotEqual(text))
            {
                ReleaseTextures();
                Text.Assign(text);
                SizeGeneration = 0;
            }
        }

        public override TextSize GetSize()
        {
            if (SizeGeneration != s_generation)
            {
                SizeGeneration = s_generation;
                if (Font != null)
                {
                    TextSize measured = Font.GetSize(Text.Value, -1);
                    if (measured.Width != Size.Width || measured.Height != Size.Height)
                    {
                        ReleaseTextures();
                        Size = measured;
                    }
                }
            }

            return Size;
        }

        public override void SetShadowColor(in Rgba color)
        {
            ShadowColor = color;
            SetShadow(true);
        }

        public override void SetShadow(bool shadow)
        {
            Shadow = shadow;
        }

        public void ReleaseTextures()
        {
            if (_textures != null)
            {
                s_tilePool.Release(_textures);
                _textures = null;
            }
        }

        internal TextureTile? GetTextures(bool exact)
        {
            if (SizeGeneration != s_generation)
            {
                ReleaseTextures();
            }

            if (_textures == null)
            {
                Render(exact);
            }

            return _textures;
        }

        public bool TexturesHold(in TextSize grid, uint height)
        {
            if (_textures == null)
            {
                return false;
            }

            if (_textures.TotalWidth() < grid.Width || _textures.TotalHeight() < grid.Height)
            {
                ReleaseTextures();
            }
            else if (_textures.TextHeight == height)
            {
                return true;
            }

            return false;
        }

        public WString Text = new();
        public IFont? Font;
        public int ReferenceCount = 1;
        internal TextureTile? _textures;
        public TextSize Size = new();
        public int SizeGeneration = 0;
        public Rgba ShadowColor = new();
        public bool Shadow = false;

        public void Render(bool exact)
        {
            if (Font == null)
            {
                return;
            }

            TextSize grid = GetSize();
            TextSize size = grid;
            if (!exact)
            {
                grid.Width = NextPowerOfTwo(size.Width);
                grid.Height = NextPowerOfTwo(size.Height);
                if (grid.Width > s_bitmap.Width || grid.Height > s_bitmap.Height)
                {
                    return;
                }
            }

            if (TexturesHold(grid, size.Height))
            {
                return;
            }

            if (_textures == null)
            {
                TextureTile? first = null;
                TextureTile? rowStart = null;
                for (int heightLeft = (int)grid.Height; heightLeft > 0; heightLeft -= (int)s_bitmap.Height)
                {
                    uint tileHeight = (uint)heightLeft < s_bitmap.Height ? (uint)heightLeft : s_bitmap.Height;
                    TextureTile? previous = null;
                    for (int widthLeft = (int)grid.Width; widthLeft > 0; widthLeft -= (int)s_bitmap.Width)
                    {
                        TextureTile? tile = s_tilePool.Get((uint)widthLeft < s_bitmap.Width ? (uint)widthLeft : s_bitmap.Width, tileHeight);
                        if (tile == null)
                        {
                            s_tilePool.Release(first);
                            return;
                        }
                        if (previous == null)
                        {
                            if (rowStart == null)
                            {
                                first = tile;
                            }
                            else
                            {
                                rowStart._firstOfNextRow = tile;
                            }

                            rowStart = tile;
                        }
                        else
                        {
                            previous._nextInRow = tile;
                        }

                        previous = tile;
                        tile.TextX = grid.Width - (uint)widthLeft;
                        tile.TextY = grid.Height - (uint)heightLeft;
                    }
                }

                if (first == null)
                {
                    return;
                }

                _textures = first;
            }

            bool succeeded = true;
            TextureTile? row = _textures;
            using ScopedSelectObject select = new ScopedSelectObject(s_bitmap.DeviceContext, Font.GetFontHandle());
            for (int heightLeft = (int)size.Height; heightLeft > 0; heightLeft -= (int)s_bitmap.Height)
            {
                uint tileHeight = (uint)heightLeft < s_bitmap.Height ? (uint)heightLeft : s_bitmap.Height;
                TextureTile? tile = row;
                for (int widthLeft = (int)size.Width; widthLeft > 0; tile = Require(tile)._nextInRow, widthLeft -= (int)s_bitmap.Width)
                {
                    uint tileWidth = (uint)widthLeft < s_bitmap.Width ? (uint)widthLeft : s_bitmap.Width;
                    TextureTile held = Require(tile);
                    held.UsedWidth = tileWidth;
                    held.UsedHeight = tileHeight;

                    global::Liberty.Platform.Interop.Rect rect = new global::Liberty.Platform.Interop.Rect { Left = 0, Top = 0, Right = (int)tileWidth, Bottom = (int)tileHeight };
                    if (!global::Liberty.Platform.Interop.Gdi.ExtTextOut(s_bitmap.DeviceContext, -(int)held.TextX, -(int)held.TextY, OpaqueTextBackground, rect, Require(Text.ToString()), (int)Text.Length()))
                    {
                        GameLog.Warning("RenderedString: ExtTextOutW failed.");
                        succeeded = false;
                    }
                    else if (succeeded)
                    {
                        global::Liberty.Platform.Interop.Gdi.SelectObject(s_bitmap.DeviceContext, s_bitmap.PreviousBitmap);
                        global::Liberty.Platform.Interop.Gdi.GetDibBits(s_bitmap.DeviceContext, s_bitmap.BitmapHandle, 0, s_bitmap.Height, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<ushort>(s_bitmap.Bits)), ref s_bitmap.Format, DibRgbColors);
                        global::Liberty.Platform.Interop.Gdi.SelectObject(s_bitmap.DeviceContext, s_bitmap.BitmapHandle);

                        ushort[] source = s_bitmap.Bits;
                        int sourceIndex = 0;
                        global::Liberty.Graphics.LockedLevel locked = default;
                        if (RenderHost.Pipeline.LockTexture(held.Handle, 0, out locked) == global::Liberty.Graphics.GraphicsResult.Ok)
                        {
                            global::System.Span<byte> bytes = locked.Bytes;
                            int destination = 0;
                            for (uint pixelRow = 0; pixelRow < tileHeight; pixelRow++)
                            {
                                global::System.Span<ushort> pixels = global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(bytes.Slice(destination));
                                for (uint pixelColumn = 0; pixelColumn < tileWidth; pixelColumn++)
                                {
                                    pixels[(int)pixelColumn] = (ushort)(source[sourceIndex + (int)pixelColumn] | ((source[sourceIndex + (int)pixelColumn] != 0 ? 1 : 0) << 15));
                                }

                                sourceIndex += (int)s_bitmap.Width;
                                destination += (int)locked.Pitch;
                            }

                            RenderHost.Pipeline.UnlockTexture(held.Handle, 0);
                        }
                        else
                        {
                            GameLog.Warning("RenderedString: Could not lock texture.");
                            succeeded = false;
                        }
                    }
                }

                row = Require(row)._firstOfNextRow;
            }

            if (succeeded)
            {
                _textures.TextHeight = size.Height;
            }
        }

        public override void Draw(global::System.ReadOnlySpan<float> position, float leftCutoff, float rightCutoff)
        {
            if (!ClientConfig.IsOptionOn(ConfigOption.Text))
            {
                return;
            }

            if (Text.Value == null || Text.Value.Length == 0)
            {
                return;
            }

            float offset = (float)((DisplayManager.ScreenWidth > 800 ? 1 : 0) + 1);
            global::System.Span<float> origin = stackalloc float[] { global::System.MathF.Floor(position[0]), global::System.MathF.Floor(position[1]) };
            TextSize textSize = GetSize();
            int clipLeft = 0;
            int clipRight = DisplayManager.ScreenWidth - 1;
            int cutLeft = DoubleToInt(global::System.Math.Floor((double)leftCutoff));
            int cutRight = DoubleToInt(global::System.Math.Floor((double)rightCutoff));
            if (cutRight > 0 || cutLeft > 0)
            {
                clipRight = FloatToInt(origin[0] - cutLeft + textSize.Width - cutRight);
                if (clipRight < 0)
                {
                    clipRight = 0;
                }

                if (clipRight > DisplayManager.ScreenWidth - 1)
                {
                    clipRight = DisplayManager.ScreenWidth - 1;
                }

                if (cutLeft > 0)
                {
                    clipLeft = FloatToInt(origin[0]);
                    origin[0] -= cutLeft;
                    if (clipLeft < 0)
                    {
                        clipLeft = 0;
                    }
                }
            }

            QuadCache.SetGroup(s_quadGroup);
            for (TextureTile? row = GetTextures(true); row != null; row = row._firstOfNextRow)
            {
                for (TextureTile? tile = row; tile != null; tile = tile._nextInRow)
                {
                    float tileX = tile.TextX + origin[0] - 0.5f;
                    float tileY = tile.TextY + origin[1] - 0.5f;
                    QuadRect uv = new QuadRect { X0 = 0.0f, Y0 = 0.0f, X1 = (float)tile.UsedWidth / (float)tile.Width, Y1 = (float)tile.UsedHeight / (float)tile.Height };
                    QuadImage image = new QuadImage();
                    image.Texture = tile.Handle;
                    QuadCache.Batch batch = QuadCache.GetBatch(image, QuadBlend.Alpha, false);
                    QuadRect quad = new QuadRect { X0 = tileX, Y0 = tileY, X1 = tile.UsedWidth + tileX, Y1 = tile.UsedHeight + tileY };
                    QuadRect shadowQuad = new QuadRect { X0 = quad.X0 + offset, Y0 = quad.Y0 + offset, X1 = quad.X1 + offset, Y1 = quad.Y1 + offset };
                    if (!QuadCache.Clip(ref quad.X0, ref quad.X1, ref uv.X0, ref uv.X1, (float)clipLeft, (float)clipRight, quad.X1 - quad.X0 + 1.0f))
                    {
                        continue;
                    }

                    if (!QuadCache.Clip(ref quad.Y0, ref quad.Y1, ref uv.Y0, ref uv.Y1, 0.0f, (float)(DisplayManager.ScreenHeight - 1), quad.Y1 - quad.Y0 + 1.0f))
                    {
                        return;
                    }

                    if (Shadow)
                    {
                        QuadRect shadowUv = new QuadRect { X0 = 0.0f, Y0 = 0.0f, X1 = (float)tile.UsedWidth / (float)tile.Width, Y1 = (float)tile.UsedHeight / (float)tile.Height };
                        if (QuadCache.Clip(ref shadowQuad.X0, ref shadowQuad.X1, ref shadowUv.X0, ref shadowUv.X1, (float)clipLeft, (float)clipRight, shadowQuad.X1 - shadowQuad.X0 + 1.0f) &&
                            QuadCache.Clip(ref shadowQuad.Y0, ref shadowQuad.Y1, ref shadowUv.Y0, ref shadowUv.Y1, 0.0f, (float)(DisplayManager.ScreenHeight - 1), shadowQuad.Y1 - shadowQuad.Y0 + 1.0f))
                        {
                            batch.AddQuad(shadowQuad, shadowUv, QuadColor(ShadowColor));
                        }
                    }

                    batch.AddQuad(quad, uv, QuadColor(s_textColor));
                }
            }
        }
    }

    public class NumberGlyphs
    {
        public NumberGlyphs(IFont font)
        {
            this.OwnerFont = font;
        }

        protected virtual void Destruct()
        {
            Reset();
        }

        public void Delete() => Destruct();

        public int Release()
        {
            int result = --ReferenceCount;
            if (result <= 0)
            {
                Delete();
            }

            return result;
        }

        public int GetWidth(int index)
        {
            Update();
            return Widths[index];
        }

        public ref readonly QuadRect GetUv(int index)
        {
            Update();
            return ref Uv[index];
        }

        public void Reset()
        {
            if (_string != null)
            {
                _string.Release();
                _string = null;
            }

            WidthsGeneration = 0;
        }

        internal RenderedString? _string;
        public int WidthsGeneration = 0;
        public int[] Widths = new int[NumberCharCount + 1];
        public QuadRect[] Uv = new QuadRect[NumberCharCount];
        public IFont OwnerFont;
        public int ReferenceCount = 1;

        internal RenderedString? GetString()
        {
            if (_string == null)
            {
                _string = (RenderedString)Font.CreateString();
                _string.SetFont(OwnerFont);
                _string.Text.Assign(s_numberText.Value, s_numberText.Capacity);
                if (_string.GetTextures(false) == null)
                {
                    _string.Release();
                    _string = null;
                }
            }

            return _string;
        }

        public void Update()
        {
            if (WidthsGeneration == s_generation)
            {
                return;
            }

            RenderedString? rendered = GetString();
            if (rendered == null)
            {
                return;
            }

            WidthsGeneration = s_generation;
            TextureTile? texture = rendered.GetTextures(false);
            if (texture == null)
            {
                return;
            }

            OwnerFont.GetWidths(NumberChars, (int)rendered.Text.Capacity, Widths);
            float bottom = (float)texture.UsedHeight / (float)texture.Height;
            float left = 0.0f;
            float pixelX = 0.0f;
            for (int charIndex = 0; charIndex < NumberCharCount; charIndex++)
            {
                pixelX += Widths[charIndex];
                float right = pixelX / texture.Width;
                Uv[charIndex].X0 = left;
                Uv[charIndex].Y0 = 0.0f;
                Uv[charIndex].X1 = right;
                Uv[charIndex].Y1 = bottom;
                left = right;
            }
        }
    }

    public class GlyphNumberString : Font.NumberString
    {
        public GlyphNumberString()
        {
            SetShadowColor(s_shadowColor);
        }

        protected virtual void Destruct()
        {
            if (_glyphs != null)
            {
                ReleaseGlyphs(_glyphs);
            }
        }

        public void Delete() => Destruct();

        public override void AddRef()
        {
            ++ReferenceCount;
        }

        public override void Release()
        {
            int result = --ReferenceCount;
            if (result <= 0)
            {
                Delete();
            }
        }

        public override void SetFont(IFont? font)
        {
            if (Font != font)
            {
                Font = font;
                if (_glyphs != null)
                {
                    ReleaseGlyphs(_glyphs);
                }

                SizeGeneration = 0;
            }
        }

        public override IFont? GetFont()
        {
            return Font;
        }

        public override string? GetText()
        {
            return "";
        }

        public override void SetText(string? text)
        {
        }

        public override void SetShadowColor(in Rgba color)
        {
            ShadowColor = color;
            SetShadow(true);
        }

        public override void SetShadow(bool shadow)
        {
            Shadow = shadow;
        }

        public List<byte> GlyphIndices = [];
        public IFont? Font;
        public int ReferenceCount = 1;
        public Rgba ShadowColor = new();
        public bool Shadow = false;
        public int SizeGeneration = 0;
        public TextSize Size = new();
        internal NumberGlyphs? _glyphs;

        public override void Draw(global::System.ReadOnlySpan<float> position, float leftCutoff, float rightCutoff)
        {
            if (GlyphIndices.Count == 0)
            {
                return;
            }

            if (_glyphs == null)
            {
                _glyphs = GetNumberGlyphs(Font);
            }

            NumberGlyphs? entry = _glyphs;
            if (entry == null)
            {
                return;
            }

            RenderedString? rendered = entry.GetString();
            if (rendered == null)
            {
                return;
            }

            TextureTile? texture = rendered.GetTextures(false);
            if (texture == null)
            {
                return;
            }

            QuadCache.SetGroup(s_quadGroup);
            float offset = (float)((DisplayManager.ScreenWidth > 800 ? 1 : 0) + 1);
            float startX = (float)(global::System.Math.Floor((double)position[0]) - 0.5);
            float startY = (float)(global::System.Math.Floor((double)position[1]) - 0.5);
            QuadImage image = new QuadImage();
            image.Texture = texture.Handle;
            QuadCache.Batch batch = QuadCache.GetBatch(image, QuadBlend.Alpha, true);
            entry.Update();
            TextSize textSize = GetSize();

            QuadRect quad = new QuadRect { X0 = startX, Y0 = startY, X1 = textSize.Width + startX + offset, Y1 = textSize.Height + startY + offset };
            QuadRect uv = new QuadRect { X0 = 0.0f, Y0 = entry.Uv[0].Y0, X1 = 1.0f, Y1 = entry.Uv[0].Y1 };
            if (!QuadCache.Clip(ref quad.Y0, ref quad.Y1, ref uv.Y0, ref uv.Y1, 0.0f, (float)(DisplayManager.ScreenHeight - 1), quad.Y1 - quad.Y0 + 1.0f))
            {
                return;
            }

            if (!QuadCache.Clip(ref quad.X0, ref quad.X1, ref uv.X0, ref uv.X1, 0.0f, (float)(DisplayManager.ScreenWidth - 1), quad.X1 - quad.X0 + 1.0f))
            {
                return;
            }

            float penX = startX;
            foreach (byte index in GlyphIndices)
            {
                float charWidth = (float)entry.GetWidth(index);
                ref readonly QuadRect charUv = ref entry.GetUv(index);
                float charLeft = penX;
                penX += charWidth;
                if (charLeft < quad.X0)
                {
                    continue;
                }

                if (penX >= quad.X1)
                {
                    return;
                }

                if (Shadow)
                {
                    QuadRect shadowQuad = new QuadRect { X0 = charLeft + offset, Y0 = quad.Y0 + offset, X1 = penX + offset, Y1 = quad.Y1 };
                    QuadRect shadowUv = new QuadRect { X0 = charUv.X0, Y0 = uv.Y0, X1 = charUv.X1, Y1 = uv.Y1 };
                    if (QuadCache.Clip(ref shadowQuad.X0, ref shadowQuad.X1, ref shadowUv.X0, ref shadowUv.X1, 0.0f, (float)(DisplayManager.ScreenWidth - 1), shadowQuad.X1 - shadowQuad.X0 + 1.0f))
                    {
                        batch.AddQuad(shadowQuad, shadowUv, QuadColor(ShadowColor));
                    }
                }

                QuadRect charQuad = new QuadRect { X0 = charLeft, Y0 = quad.Y0, X1 = penX, Y1 = quad.Y1 - offset };
                QuadRect clippedUv = new QuadRect { X0 = charUv.X0, Y0 = uv.Y0, X1 = charUv.X1, Y1 = uv.Y1 };
                if (charQuad.Y1 >= quad.Y0)
                {
                    batch.AddQuad(charQuad, clippedUv, QuadColor(s_textColor));
                }
            }
        }

        private static bool s_printNumbersReady = false;

        private static sbyte[] s_printNumberIndex = new sbyte[256];

        public override void Print(string text)
        {
            GlyphIndices.Clear();

            if (!s_printNumbersReady)
            {
                s_printNumbersReady = true;
                for (int charIndex = 0; charIndex < NumberChars.Length; charIndex++)
                {
                    s_printNumberIndex[NumberChars[charIndex]] = (sbyte)charIndex;
                }
            }

            foreach (char character in text)
            {
                GlyphIndices.Add((byte)s_printNumberIndex[(byte)character]);
            }

            SizeGeneration = 0;
        }

        private void ReleaseGlyphs(NumberGlyphs glyphs)
        {
            IFont font = glyphs.OwnerFont;
            bool found = s_numberGlyphs.ContainsKey(font);
            int count = glyphs.Release();
            _glyphs = null;
            if (found && count <= 0)
            {
                s_numberGlyphs.Remove(font);
            }
        }

        public override TextSize GetSize()
        {
            if (SizeGeneration != s_generation)
            {
                SizeGeneration = s_generation;
                Size.Width = 0;
                Size.Height = 0;
                if (_glyphs == null)
                {
                    _glyphs = GetNumberGlyphs(Font);
                }

                NumberGlyphs? entry = _glyphs;
                if (entry != null)
                {
                    RenderedString? rendered = entry.GetString();
                    if (rendered != null)
                    {
                        Size.Height = rendered.GetSize().Height;
                        foreach (byte charIndex in GlyphIndices)
                        {
                            Size.Width += (uint)entry.GetWidth(charIndex);
                        }
                    }
                }
            }

            return Size;
        }
    }

    internal static WString s_numberText = new("-.0123456789MK%/");
    internal static Dictionary<IFont, NumberGlyphs> s_numberGlyphs = [];

    internal static NumberGlyphs? GetNumberGlyphs(IFont? font)
    {
        if (font == null)
        {
            return null;
        }

        if (s_numberGlyphs.TryGetValue(font, out NumberGlyphs? entry))
        {
            entry.ReferenceCount++;
        }
        else
        {
            entry = new NumberGlyphs(font);
            s_numberGlyphs.Add(font, entry);
        }

        return entry;
    }

    internal static void ResetNumberGlyphs()
    {
        foreach (NumberGlyphs entry in s_numberGlyphs.Values)
        {
            entry.Reset();
        }
    }

    public class Description
    {
        public string? Face;
        public float FixedHeight = 0.0f;
        public bool Bold = false;
        public bool Italic = false;
        public bool Underline = false;
    }

    public class GdiFont : IFont
    {
        protected virtual void Destruct()
        {
            Release();
        }

        public void Delete() => Destruct();

        public string GetNickname()
        {
            return Nickname;
        }

        public float GetFixedHeight()
        {
            return FixedHeight;
        }

        public nint GetFontHandle()
        {
            Validate();
            return FontHandle;
        }

        public int GetHeight()
        {
            Validate();
            if (FontHandle != 0)
            {
                return Metrics.tmHeight;
            }

            return GetPixelHeight();
        }

        public int GetPixelHeight()
        {
            return PixelHeight;
        }

        public void Release()
        {
            FontHandle = 0;
            DeviceContext = 0;
            FontHandleGeneration = 0;
        }

        public void SetNickname(string? nickname)
        {
            if (Name.Length == 0)
            {
                Name = nickname ?? "";
            }

            Nickname = nickname ?? "";
        }

        public void CharWidth(uint character, ref int width)
        {
            width = 0;
            global::Liberty.Platform.Interop.Gdi.GetCharWidth32(DeviceContext, character, character, out width);
        }

        public float GetRatio(int pixelHeight, int screenWidth)
        {
            const string Sample = "In the beginning the Earth was without form and void.";
            MakeFont(pixelHeight);
            TextSize size = GetSize(Sample, -1);
            return (float)size.Width / screenWidth;
        }

        public void Validate()
        {
            if (FontHandleGeneration != s_generation)
            {
                FontHandleGeneration = s_generation;
                float pixels = GetFixedHeight() * DisplayManager.ScreenHeight;
                int offset = GetOffset();
                MakeFont(DoubleToInt(global::System.Math.Floor(offset + pixels + 0.5)));
            }
        }

        public string Nickname = "";
        public string Name = "";
        public string Face = "";
        public float FixedHeight = 0.0f;
        public int PixelHeight = 0;
        public nint DeviceContext;
        public global::Liberty.Platform.Interop.Gdi.Logfont Logfont;
        public nint FontHandle;
        public int FontHandleHeight = 0;
        public global::Liberty.Platform.Interop.Gdi.TextMetric Metrics;
        public int FontHandleGeneration = 0;
        public Dictionary<int, int> HeightOffsetsByScreenWidth = [];

        internal bool Init(Description description)
        {
            Release();

            Face = description.Face ?? "";

            Logfont = default;
            Logfont.lfWeight = description.Bold ? FontWeightBold : FontWeightNormal;
            Logfont.lfCharSet = DefaultCharacterSet;
            Logfont.lfOutPrecision = TrueTypeOutputPrecision;
            Logfont.lfClipPrecision = DefaultClipPrecision;
            Logfont.lfQuality = AntialiasedQuality;
            Logfont.lfPitchAndFamily = DefaultPitch | AnyFontFamily;
            Logfont.LfFaceName = Face;
            Logfont.lfItalic = (byte)(description.Italic ? 1 : 0);
            Logfont.lfUnderline = (byte)(description.Underline ? 1 : 0);
            Logfont.lfStrikeOut = 0;

            if (DeviceContext == 0)
            {
                DeviceContext = global::Liberty.Platform.Interop.Gdi.CreateCompatibleDC(0);
            }

            FixedHeight = description.FixedHeight;
            Validate();
            PixelHeight = Metrics.tmHeight;
            Name = $"{description.Face},{PixelHeight}";
            return true;
        }

        public void MakeFont(int pixelHeight)
        {
            if (FontHandle != 0)
            {
                if (FontHandleHeight == pixelHeight || pixelHeight == Metrics.tmHeight)
                {
                    return;
                }

                global::Liberty.Platform.Interop.Gdi.DeleteObject(FontHandle);
                FontHandle = 0;
            }

            Logfont.lfHeight = pixelHeight;
            FontHandle = global::Liberty.Platform.Interop.Gdi.CreateFontIndirect(Logfont);
            if (FontHandle == 0)
            {
                GameLog.Error($"failed to create font {Nickname} height={pixelHeight}");
                return;
            }

            FontHandleHeight = pixelHeight;
            global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, FontHandle);
            global::Liberty.Platform.Interop.Gdi.GetTextMetrics(DeviceContext, out Metrics);
            FontHandleGeneration = s_generation;
        }

        public int FindOffset(float fixedHeight, int screenWidth, int screenHeight, float targetRatio)
        {
            int offset = 0;
            int pixels = DoubleToInt(global::System.Math.Floor(screenHeight * fixedHeight + 0.5));
            float ratio = GetRatio(pixels, screenWidth);
            int step = ratio > targetRatio ? -1 : 1;
            while (global::System.Math.Abs((double)(ratio - targetRatio)) > 0.001 && (uint)GetHeight() <= (uint)(pixels + offset))
            {
                ratio = GetRatio(pixels + step + offset, screenWidth);
                if (step > 0)
                {
                    if (ratio > targetRatio)
                    {
                        break;
                    }

                    offset += step;
                    continue;
                }

                offset += step;
                if (ratio <= targetRatio)
                {
                    break;
                }

                if (pixels + offset <= 4)
                {
                    break;
                }
            }

            return offset;
        }

        public int GetOffset()
        {
            if (FixedHeight == 0.0f)
            {
                return 0;
            }

            if (HeightOffsetsByScreenWidth.TryGetValue(DisplayManager.ScreenWidth, out int known))
            {
                return known;
            }

            bool hadFont = FontHandle != 0;
            int previousHeight = FontHandleHeight;
            int pixels = DoubleToInt(global::System.Math.Floor(FixedHeight * 600.0f + 0.5));
            float target = GetRatio(pixels, 800);
            int offset = FindOffset(FixedHeight, DisplayManager.ScreenWidth, DisplayManager.ScreenHeight, target);
            HeightOffsetsByScreenWidth[DisplayManager.ScreenWidth] = offset;
            if (hadFont)
            {
                MakeFont(previousHeight);
            }

            return offset;
        }

        public TextSize GetSize(string? text, int length)
        {
            Validate();
            if (text == null || length == 0)
            {
                return new TextSize(0, 0);
            }

            nint context = DeviceContext;
            nint previousObject = global::Liberty.Platform.Interop.Gdi.SelectObject(context, FontHandle);
            if (length == -1)
            {
                length = text.Length;
            }

            global::Liberty.Platform.Interop.Gdi.Size size;
            TextSize result = new TextSize(0, 0);
            if (global::Liberty.Platform.Interop.Gdi.GetTextExtentPoint32(DeviceContext, text, length, out size))
            {
                result = new TextSize((uint)size.cx, (uint)size.cy);
            }

            global::Liberty.Platform.Interop.Gdi.SelectObject(context, previousObject);
            return result;
        }

        public float GetCharWidth(char character)
        {
            Validate();
            nint context = DeviceContext;
            nint previousObject = global::Liberty.Platform.Interop.Gdi.SelectObject(context, FontHandle);
            int width = 0;
            CharWidth(character, ref width);
            global::Liberty.Platform.Interop.Gdi.SelectObject(context, previousObject);
            return (float)width;
        }

        public void GetWidths(string text, int length, global::System.Span<int> widths)
        {
            Validate();
            nint context = DeviceContext;
            nint previousObject = global::Liberty.Platform.Interop.Gdi.SelectObject(context, FontHandle);
            if (length == -1)
            {
                length = text.Length;
            }

            for (int charIndex = 0; charIndex < length; charIndex++)
            {
                int width = 0;
                CharWidth(charIndex < text.Length ? text[charIndex] : '\0', ref width);
                widths[charIndex] = width;
            }

            global::Liberty.Platform.Interop.Gdi.SelectObject(context, previousObject);
        }

        public int CountFit(uint width, string text, int length)
        {
            Validate();
            int count = 0;
            uint used = 0;
            uint chars = length == -1 ? (uint)text.Length : (uint)length;
            nint context = DeviceContext;
            nint previousObject = global::Liberty.Platform.Interop.Gdi.SelectObject(context, FontHandle);
            for (uint charIndex = 0; charIndex < chars && used < width; charIndex++)
            {
                int charWidth = 0;
                CharWidth(charIndex < text.Length ? text[(int)charIndex] : '\0', ref charWidth);
                if (used + (uint)charWidth > width)
                {
                    break;
                }

                count++;
                used += (uint)charWidth;
            }

            global::Liberty.Platform.Interop.Gdi.SelectObject(context, previousObject);
            return count;
        }
    }

    internal static List<GdiFont> s_fonts = [];
}
