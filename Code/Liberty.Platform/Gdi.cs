using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static unsafe partial class Gdi
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LOGFONT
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

        public string lfFaceName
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
                for (int i = 0; i < value.Length && i < bytes.Length - 1; i++)
                {
                    bytes[i] = (byte)value[i];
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
    public struct TEXTMETRIC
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
    public struct BITMAP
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
    public struct BITMAPINFOHEADER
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
    public struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    public struct BITMAPFILEHEADER
    {
        public ushort bfType;
        public uint bfSize;
        public ushort bfReserved1;
        public ushort bfReserved2;
        public uint bfOffBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DIBSECTION
    {
        public BITMAP dsBm;
        public BITMAPINFOHEADER dsBmih;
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
    public static partial int ReleaseDC(nint window, nint dc);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateCompatibleDC(nint dc);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint dc);

    [LibraryImport("gdi32.dll")]
    public static partial nint SelectObject(nint dc, nint handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint handle);

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateSolidBrush(uint color);

    public static int FillRect(nint dc, in Rect rect, nint brush)
    {
        fixed (Rect* pointer = &rect)
        {
            return FillRectImport(dc, pointer, brush);
        }
    }

    public static int GetObject(nint handle, out DIBSECTION section)
    {
        fixed (DIBSECTION* pointer = &section)
        {
            *pointer = default;
            return GetObjectW(handle, sizeof(DIBSECTION), pointer);
        }
    }

    public static int GetObject(nint handle, out BITMAP bitmap)
    {
        fixed (BITMAP* pointer = &bitmap)
        {
            *pointer = default;
            return GetObjectW(handle, sizeof(BITMAP), pointer);
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial nint CreateCompatibleBitmap(nint dc, int width, int height);

    public static nint CreateDIBSection(nint dc, in BITMAPINFOHEADER header, uint usage, out nint bits, nint section, uint offset)
    {
        BITMAPINFO info = default;
        info.bmiHeader = header;
        nint pixels = 0;
        nint bitmap = CreateDIBSectionImport(dc, &info, usage, &pixels, section, offset);
        bits = pixels;
        return bitmap;
    }

    public static int GetDIBits(nint dc, nint bitmap, uint start, uint lines, Span<byte> bits, ref BITMAPINFO info, uint usage)
    {
        fixed (byte* pixels = bits)
        {
            return GetDIBitsCore(dc, bitmap, start, lines, bits.IsEmpty ? null : pixels, ref info, usage);
        }
    }

    public static int GetDIBits(nint dc, nint bitmap, uint start, uint lines, ref BITMAPINFO info, uint usage) =>
        GetDIBitsCore(dc, bitmap, start, lines, null, ref info, usage);

    private static int GetDIBitsCore(nint dc, nint bitmap, uint start, uint lines, byte* pixels, ref BITMAPINFO info, uint usage)
    {
        const int Room = 40 + 256 * 4;
        byte* buffer = stackalloc byte[Room];
        new Span<byte>(buffer, Room).Clear();
        *(BITMAPINFO*)buffer = info;
        int result = GetDIBitsImport(dc, bitmap, start, lines, pixels, buffer, usage);
        info = *(BITMAPINFO*)buffer;
        return result;
    }

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool StretchBlt(nint dc, int x, int y, int width, int height, nint source, int sourceX, int sourceY,
        int sourceWidth, int sourceHeight, uint operation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PrintWindow(nint window, nint dc, uint flags);

    public static nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags)
    {
        fixed (char* text = name)
        {
            return LoadImageW(instance, text, type, width, height, flags);
        }
    }

    public static nint LoadImage(nint instance, int resource, uint type, int width, int height, uint flags) =>
        LoadImageW(instance, (char*)(nint)(ushort)resource, type, width, height, flags);

    public static nint CreateFontIndirect(in LOGFONT font)
    {
        fixed (LOGFONT* pointer = &font)
        {
            return CreateFontIndirectA(pointer);
        }
    }

    public static bool GetTextMetrics(nint dc, out TEXTMETRIC metrics)
    {
        fixed (TEXTMETRIC* pointer = &metrics)
        {
            *pointer = default;
            return GetTextMetricsA(dc, pointer) != 0;
        }
    }

    public static bool GetCharWidth32(nint dc, uint first, uint last, out int width)
    {
        if (first != last)
        {
            throw new ArgumentException("one character only", nameof(last));
        }
        int value = 0;
        bool result = GetCharWidth32W(dc, first, last, &value) != 0;
        width = value;
        return result;
    }

    public static bool GetTextExtentPoint32(nint dc, string text, int count, out SIZE size)
    {
        SIZE extent = default;
        bool result;
        fixed (char* characters = text)
        {
            result = GetTextExtentPoint32W(dc, characters, Math.Min(count, text.Length), &extent) != 0;
        }
        size = extent;
        return result;
    }

    public static bool GetTextExtentExPoint(nint dc, string text, int count, int maxExtent, out int fit, out SIZE size)
    {
        SIZE extent = default;
        int fitted = 0;
        bool result;
        fixed (char* characters = text)
        {
            result = GetTextExtentExPointW(dc, characters, Math.Min(count, text.Length), maxExtent, &fitted, null, &extent) != 0;
        }
        fit = fitted;
        size = extent;
        return result;
    }

    public static bool ExtTextOut(nint dc, int x, int y, uint options, string text, int count)
    {
        fixed (char* characters = text)
        {
            return ExtTextOutW(dc, x, y, options, null, characters, (uint)Math.Min(count, text.Length), null) != 0;
        }
    }

    public static bool ExtTextOut(nint dc, int x, int y, uint options, in Rect rect, string text, int count)
    {
        fixed (Rect* bounds = &rect)
        fixed (char* characters = text)
        {
            return ExtTextOutW(dc, x, y, options, bounds, characters, (uint)Math.Min(count, text.Length), null) != 0;
        }
    }

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextAlign(nint dc, uint align);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextColor(nint dc, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetBkColor(nint dc, uint color);

    [LibraryImport("gdi32.dll")]
    public static partial int SetBkMode(nint dc, int mode);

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
    public static partial int SelectClipRgn(nint dc, nint region);

    [LibraryImport("gdi32.dll")]
    public static partial int GetClipRgn(nint dc, nint region);

    public static int GetRgnBox(nint region, out Rect rect)
    {
        Rect box = default;
        int result = GetRgnBoxImport(region, &box);
        rect = box;
        return result;
    }

    [LibraryImport("user32.dll", EntryPoint = "FillRect")]
    private static partial int FillRectImport(nint dc, Rect* rect, nint brush);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(nint handle, int size, void* buffer);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateDIBSection")]
    private static partial nint CreateDIBSectionImport(nint dc, BITMAPINFO* info, uint usage, nint* bits, nint section, uint offset);

    [LibraryImport("gdi32.dll", EntryPoint = "GetDIBits")]
    private static partial int GetDIBitsImport(nint dc, nint bitmap, uint start, uint lines, void* bits, void* info, uint usage);

    [LibraryImport("user32.dll")]
    private static partial nint LoadImageW(nint instance, char* name, uint type, int width, int height, uint flags);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateFontIndirectA(LOGFONT* font);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextMetricsA(nint dc, TEXTMETRIC* metrics);

    [LibraryImport("gdi32.dll")]
    private static partial int GetCharWidth32W(nint dc, uint first, uint last, int* widths);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextExtentPoint32W(nint dc, char* text, int count, SIZE* size);

    [LibraryImport("gdi32.dll")]
    private static partial int GetTextExtentExPointW(nint dc, char* text, int count, int maxExtent, int* fit, int* extents, SIZE* size);

    [LibraryImport("gdi32.dll")]
    private static partial int ExtTextOutW(nint dc, int x, int y, uint options, Rect* rect, char* text, uint count, int* spacing);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateRectRgnIndirect")]
    private static partial nint CreateRectRgnIndirectImport(Rect* rect);

    [LibraryImport("gdi32.dll", EntryPoint = "GetRgnBox")]
    private static partial int GetRgnBoxImport(nint region, Rect* rect);
}
