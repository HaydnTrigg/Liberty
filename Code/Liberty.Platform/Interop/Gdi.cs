using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static unsafe partial class Gdi
{
    public enum BackgroundMode
    {
        Transparent = 1,
        Opaque = 2,
    }

    public enum TextAlign : uint
    {
        TopLeft = 0,
    }

    [Flags]
    public enum TextOutOptions : uint
    {
        None = 0,
        Opaque = 0x2,
    }

    public enum RasterOperation : uint
    {
        SourceCopy = 0x00CC0020,
    }

    public enum BitmapCompression : uint
    {
        Rgb = 0,
        BitFields = 3,
    }

    private const uint ImageBitmap = 0;
    private const uint LoadFromFile = 0x0010;
    private const uint LoadCreateDibSection = 0x2000;
    private const uint DibRgbColors = 0;
    private const int FontWeightNormal = 400;
    private const int FontWeightBold = 700;
    private const byte DefaultCharacterSet = 1;
    private const byte TrueTypePrecision = 4;
    private const byte AntialiasedQuality = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct Size
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Logfont
    {
        public int lfHeight;
        public int lfWidth;
        public int lfEscapement;
        public int lfOrientation;
        public int lfWeight;
        public byte lfItalic;
        public byte lfUnderline;
        public byte lfStrikeOut;
        public byte lfCharSet;
        public byte lfOutPrecision;
        public byte lfClipPrecision;
        public byte lfQuality;
        public byte lfPitchAndFamily;
        private FaceName faceName;

        public static Logfont Antialiased(string face, int height, bool bold, bool italic, bool underline) => new()
        {
            lfHeight = height,
            lfWeight = bold ? FontWeightBold : FontWeightNormal,
            lfCharSet = DefaultCharacterSet,
            lfOutPrecision = TrueTypePrecision,
            lfQuality = AntialiasedQuality,
            lfItalic = (byte)(italic ? 1 : 0),
            lfUnderline = (byte)(underline ? 1 : 0),
            LfFaceName = face,
        };

        public string LfFaceName
        {
            readonly get
            {
                ReadOnlySpan<byte> bytes = faceName;
                int length = bytes.IndexOf((byte)0);
                return System.Text.Encoding.Latin1.GetString(bytes[..(length < 0 ? bytes.Length : length)]);
            }
            set
            {
                Span<byte> bytes = faceName;
                bytes.Clear();
                for (int index = 0; index < value.Length && index < bytes.Length - 1; index++)
                {
                    bytes[index] = (byte)value[index];
                }
            }
        }

        [InlineArray(32)]
        private struct FaceName
        {
            private byte first;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TextMetric
    {
        public int tmHeight;
        public int tmAscent;
        public int tmDescent;
        public int tmInternalLeading;
        public int tmExternalLeading;
        public int tmAveCharWidth;
        public int tmMaxCharWidth;
        public int tmWeight;
        public int tmOverhang;
        public int tmDigitizedAspectX;
        public int tmDigitizedAspectY;
        public byte tmFirstChar;
        public byte tmLastChar;
        public byte tmDefaultChar;
        public byte tmBreakChar;
        public byte tmItalic;
        public byte tmUnderlined;
        public byte tmStruckOut;
        public byte tmPitchAndFamily;
        public byte tmCharSet;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Bitmap
    {
        public int bmType;
        public int bmWidth;
        public int bmHeight;
        public int bmWidthBytes;
        public ushort bmPlanes;
        public ushort bmBitsPixel;
        public nint bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfoHeader
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public BitmapCompression biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfo
    {
        public BitmapInfoHeader bmiHeader;
        public uint bmiColors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    public struct BitmapFileHeader
    {
        public ushort bfType;
        public uint bfSize;
        public ushort bfReserved1;
        public ushort bfReserved2;
        public uint bfOffBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DibSection
    {
        public Bitmap dsBm;
        public BitmapInfoHeader dsBmih;
        public Bitfields dsBitfields;
        public nint dshSection;
        public uint dsOffset;

        [InlineArray(3)]
        public struct Bitfields
        {
            private uint first;
        }
    }

    public const int BlackBrush = 4;

    [LibraryImport("gdi32.dll")]
    public static partial nint GetStockObject(int index);

    [LibraryImport("user32.dll")]
    public static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    public static partial int ReleaseDC(nint window, nint deviceContext);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateCompatibleDC(nint deviceContext);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint deviceContext);

    [LibraryImport("gdi32.dll")]
    public static partial nint SelectObject(nint deviceContext, nint handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint handle);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateSolidBrush(uint color);

    [LibraryImport("user32.dll")]
    public static partial int FillRect(nint deviceContext, in Rect rect, nint brush);

    public static int GetObject(nint handle, out DibSection section) => GetObjectW(handle, sizeof(DibSection), out section);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateCompatibleBitmap(nint deviceContext, int width, int height);

    public static nint CreateDibSection(nint deviceContext, in BitmapInfoHeader header, out nint bits) =>
        CreateDIBSection(deviceContext, new BitmapInfo { bmiHeader = header }, DibRgbColors, out bits, 0, 0);

    public static int GetDibBits(nint deviceContext, nint bitmap, uint start, uint lines, Span<byte> bits, ref BitmapInfo info)
    {
        fixed (byte* pixels = bits)
        {
            return GetDibBitsCore(deviceContext, bitmap, start, lines, bits.IsEmpty ? null : pixels, ref info);
        }
    }

    public static void GetDibBits(nint deviceContext, nint bitmap, uint start, uint lines, ref BitmapInfo info) =>
        GetDibBitsCore(deviceContext, bitmap, start, lines, null, ref info);

    private static int GetDibBitsCore(nint deviceContext, nint bitmap, uint start, uint lines, byte* pixels, ref BitmapInfo info)
    {
        const int HeaderAndColorTableSize = 40 + 256 * 4;
        byte* buffer = stackalloc byte[HeaderAndColorTableSize];
        new Span<byte>(buffer, HeaderAndColorTableSize).Clear();
        *(BitmapInfo*)buffer = info;
        int result = GetDIBits(deviceContext, bitmap, start, lines, pixels, buffer, DibRgbColors);
        info = *(BitmapInfo*)buffer;
        return result;
    }

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool StretchBlt(nint deviceContext, int x, int y, int width, int height, nint source, int sourceX, int sourceY,
        int sourceWidth, int sourceHeight, RasterOperation operation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PrintWindow(nint window, nint deviceContext, uint flags);

    public static nint LoadBitmapFile(string path) => LoadImageW(0, path, ImageBitmap, 0, 0, LoadFromFile | LoadCreateDibSection);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateFontIndirectA")]
    public static partial nint CreateFontIndirect(in Logfont font);

    [LibraryImport("gdi32.dll", EntryPoint = "GetTextMetricsA")]
    public static partial int GetTextMetrics(nint deviceContext, out TextMetric metrics);

    public static int GetCharWidth(nint deviceContext, uint character, out int width) =>
        GetCharWidth32W(deviceContext, character, character, out width);

    public static bool GetTextExtentPoint32(nint deviceContext, string text, int count, out Size size) =>
        GetTextExtentPoint32W(deviceContext, text, Math.Min(count, text.Length), out size) != 0;

    public static bool GetTextExtentExPoint(nint deviceContext, string text, int count, int maxExtent, out int fit) =>
        GetTextExtentExPointW(deviceContext, text, Math.Min(count, text.Length), maxExtent, out fit, null, out _) != 0;

    public static void ExtTextOut(nint deviceContext, int x, int y, TextOutOptions options, string text, int count) =>
        ExtTextOutW(deviceContext, x, y, options, null, text, (uint)Math.Min(count, text.Length), null);

    public static bool ExtTextOut(nint deviceContext, int x, int y, TextOutOptions options, in Rect rect, string text, int count)
    {
        fixed (Rect* bounds = &rect)
        {
            return ExtTextOutW(deviceContext, x, y, options, bounds, text, (uint)Math.Min(count, text.Length), null) != 0;
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextAlign(nint deviceContext, TextAlign align);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextColor(nint deviceContext, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetBkColor(nint deviceContext, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial int SetBkMode(nint deviceContext, BackgroundMode mode);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateRectRgn(int left, int top, int right, int bottom);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateRectRgnIndirect(in Rect rect);

    [LibraryImport("gdi32.dll")]
    public static partial int SelectClipRgn(nint deviceContext, nint region);

    [LibraryImport("gdi32.dll")]
    public static partial int GetClipRgn(nint deviceContext, nint region);

    [LibraryImport("gdi32.dll")]
    public static partial int GetRgnBox(nint region, out Rect rect);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint LoadImageW(nint instance, string name, uint type, int width, int height, uint flags);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(nint handle, int size, out DibSection section);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateDIBSection(nint deviceContext, in BitmapInfo info, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(nint deviceContext, nint bitmap, uint start, uint lines, void* bits, void* info, uint usage);

    [LibraryImport("gdi32.dll")]
    private static partial int GetCharWidth32W(nint deviceContext, uint first, uint last, out int width);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetTextExtentPoint32W(nint deviceContext, string text, int count, out Size size);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetTextExtentExPointW(nint deviceContext, string text, int count, int maxExtent, out int fit, int* extents, out Size size);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int ExtTextOutW(nint deviceContext, int x, int y, TextOutOptions options, Rect* rect, string text, uint count, int* spacing);
}
