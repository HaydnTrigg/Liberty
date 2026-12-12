using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static unsafe partial class Gdi
{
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
        public uint biCompression;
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

    public static void FillRect(nint deviceContext, in Rect rect, nint brush)
    {
        fixed (Rect* pointer = &rect)
        {
            FillRectImport(deviceContext, pointer, brush);
        }
    }

    public static int GetObject(nint handle, out DibSection section)
    {
        fixed (DibSection* pointer = &section)
        {
            *pointer = default;
            return GetObjectW(handle, sizeof(DibSection), pointer);
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateCompatibleBitmap(nint deviceContext, int width, int height);

    public static nint CreateDibSection(nint deviceContext, in BitmapInfoHeader header, uint usage, out nint bits, nint section, uint offset)
    {
        BitmapInfo info = default;
        info.bmiHeader = header;
        nint pixels = 0;
        nint bitmap = CreateDibSectionImport(deviceContext, &info, usage, &pixels, section, offset);
        bits = pixels;
        return bitmap;
    }

    public static int GetDibBits(nint deviceContext, nint bitmap, uint start, uint lines, Span<byte> bits, ref BitmapInfo info, uint usage)
    {
        fixed (byte* pixels = bits)
        {
            return GetDibBitsCore(deviceContext, bitmap, start, lines, bits.IsEmpty ? null : pixels, ref info, usage);
        }
    }

    public static void GetDibBits(nint deviceContext, nint bitmap, uint start, uint lines, ref BitmapInfo info, uint usage) =>
        GetDibBitsCore(deviceContext, bitmap, start, lines, null, ref info, usage);

    private static int GetDibBitsCore(nint deviceContext, nint bitmap, uint start, uint lines, byte* pixels, ref BitmapInfo info, uint usage)
    {
        const int HeaderAndColorTableSize = 40 + 256 * 4;
        byte* buffer = stackalloc byte[HeaderAndColorTableSize];
        new Span<byte>(buffer, HeaderAndColorTableSize).Clear();
        *(BitmapInfo*)buffer = info;
        int result = GetDibBitsImport(deviceContext, bitmap, start, lines, pixels, buffer, usage);
        info = *(BitmapInfo*)buffer;
        return result;
    }

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool StretchBlt(nint deviceContext, int x, int y, int width, int height, nint source, int sourceX, int sourceY,
        int sourceWidth, int sourceHeight, uint operation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PrintWindow(nint window, nint deviceContext, uint flags);

    public static nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags)
    {
        fixed (char* text = name)
        {
            return LoadImageW(instance, text, type, width, height, flags);
        }
    }

    public static nint CreateFontIndirect(in Logfont font)
    {
        fixed (Logfont* pointer = &font)
        {
            return CreateFontIndirectA(pointer);
        }
    }

    public static void GetTextMetrics(nint deviceContext, out TextMetric metrics)
    {
        fixed (TextMetric* pointer = &metrics)
        {
            *pointer = default;
            GetTextMetricsA(deviceContext, pointer);
        }
    }

    public static void GetCharWidth32(nint deviceContext, uint first, uint last, out int width)
    {
        if (first != last)
        {
            throw new ArgumentException("one character only", nameof(last));
        }
        int value = 0;
        GetCharWidth32W(deviceContext, first, last, &value);
        width = value;
    }

    public static bool GetTextExtentPoint32(nint deviceContext, string text, int count, out Size size)
    {
        Size extent = default;
        bool result;
        fixed (char* characters = text)
        {
            result = GetTextExtentPoint32W(deviceContext, characters, Math.Min(count, text.Length), &extent) != 0;
        }
        size = extent;
        return result;
    }

    public static bool GetTextExtentExPoint(nint deviceContext, string text, int count, int maxExtent, out int fit)
    {
        Size extent = default;
        int fitted = 0;
        bool result;
        fixed (char* characters = text)
        {
            result = GetTextExtentExPointW(deviceContext, characters, Math.Min(count, text.Length), maxExtent, &fitted, null, &extent) != 0;
        }
        fit = fitted;
        return result;
    }

    public static void ExtTextOut(nint deviceContext, int x, int y, uint options, string text, int count)
    {
        fixed (char* characters = text)
        {
            ExtTextOutW(deviceContext, x, y, options, null, characters, (uint)Math.Min(count, text.Length), null);
        }
    }

    public static bool ExtTextOut(nint deviceContext, int x, int y, uint options, in Rect rect, string text, int count)
    {
        fixed (Rect* bounds = &rect)
        fixed (char* characters = text)
        {
            return ExtTextOutW(deviceContext, x, y, options, bounds, characters, (uint)Math.Min(count, text.Length), null) != 0;
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextAlign(nint deviceContext, uint align);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextColor(nint deviceContext, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetBkColor(nint deviceContext, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial int SetBkMode(nint deviceContext, int mode);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateRectRgn(int left, int top, int right, int bottom);

    public static nint CreateRectRgnIndirect(in Rect rect)
    {
        fixed (Rect* pointer = &rect)
        {
            return CreateRectRgnIndirectImport(pointer);
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial int SelectClipRgn(nint deviceContext, nint region);

    [LibraryImport("gdi32.dll")]
    public static partial int GetClipRgn(nint deviceContext, nint region);

    public static void GetRgnBox(nint region, out Rect rect)
    {
        Rect box = default;
        GetRgnBoxImport(region, &box);
        rect = box;
    }

    [LibraryImport("user32.dll", EntryPoint = "FillRect")]
    private static partial int FillRectImport(nint deviceContext, Rect* rect, nint brush);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(nint handle, int size, void* buffer);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateDIBSection")]
    private static partial nint CreateDibSectionImport(nint deviceContext, BitmapInfo* info, uint usage, nint* bits, nint section, uint offset);

    [LibraryImport("gdi32.dll", EntryPoint = "GetDIBits")]
    private static partial int GetDibBitsImport(nint deviceContext, nint bitmap, uint start, uint lines, void* bits, void* info, uint usage);

    [LibraryImport("user32.dll")]
    private static partial nint LoadImageW(nint instance, char* name, uint type, int width, int height, uint flags);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateFontIndirectA(Logfont* font);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextMetricsA(nint deviceContext, TextMetric* metrics);

    [LibraryImport("gdi32.dll")]
    private static partial int GetCharWidth32W(nint deviceContext, uint first, uint last, int* widths);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextExtentPoint32W(nint deviceContext, char* text, int count, Size* size);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextExtentExPointW(nint deviceContext, char* text, int count, int maxExtent, int* fit, int* extents, Size* size);

    [LibraryImport("gdi32.dll")]
    private static partial int ExtTextOutW(nint deviceContext, int x, int y, uint options, Rect* rect, char* text, uint count, int* spacing);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateRectRgnIndirect")]
    private static partial nint CreateRectRgnIndirectImport(Rect* rect);

    [LibraryImport("gdi32.dll", EntryPoint = "GetRgnBox")]
    private static partial int GetRgnBoxImport(nint region, Rect* rect);
}
