using Liberty.Graphics.Interop;

namespace Liberty.Graphics.Resources;

internal enum SurfaceFormat : uint
{
    Unknown = 0,
    R8G8B8 = 20,
    A8R8G8B8 = 21,
    X8R8G8B8 = 22,
    R5G6B5 = 23,
    X1R5G5B5 = 24,
    A1R5G5B5 = 25,
    A4R4G4B4 = 26,
    A8 = 28,
    X4R4G4B4 = 30,
    P8 = 41,
    L8 = 50,
    A8L8 = 51,
    Dxt1 = 0x31545844,
    Dxt2 = 0x32545844,
    Dxt3 = 0x33545844,
    Dxt4 = 0x34545844,
    Dxt5 = 0x35545844,
}

internal readonly record struct PixelLayout(int Bits, uint RedMask, uint GreenMask, uint BlueMask, uint AlphaMask, bool Indexed = false)
{
    public int Bytes => (Bits + 7) / 8;

    public uint Pack(byte red, byte green, byte blue, byte alpha)
    {
        if (Indexed)
        {
            return 0xFFFFFFFF;
        }
        return PackChannel(red, RedMask) | PackChannel(green, GreenMask) | PackChannel(blue, BlueMask) | PackChannel(alpha, AlphaMask);
    }

    private static uint PackChannel(byte value, uint mask)
    {
        if (mask == 0)
        {
            return 0;
        }
        int low = System.Numerics.BitOperations.TrailingZeroCount(mask);
        int width = System.Numerics.BitOperations.PopCount(mask);
        return width >= 8 ? (uint)value << (low + width - 8) & mask : ((uint)value >> (8 - width)) << low;
    }
}

internal static class SurfaceFormats
{
    public static PixelLayout Layout(SurfaceFormat format) => format switch
    {
        SurfaceFormat.R8G8B8 => new(24, 0xFF0000, 0xFF00, 0xFF, 0),
        SurfaceFormat.A8R8G8B8 => new(32, 0xFF0000, 0xFF00, 0xFF, 0xFF000000),
        SurfaceFormat.X8R8G8B8 => new(32, 0xFF0000, 0xFF00, 0xFF, 0),
        SurfaceFormat.R5G6B5 => new(16, 0xF800, 0x7E0, 0x1F, 0),
        SurfaceFormat.X1R5G5B5 => new(16, 0x7C00, 0x3E0, 0x1F, 0),
        SurfaceFormat.A1R5G5B5 => new(16, 0x7C00, 0x3E0, 0x1F, 0x8000),
        SurfaceFormat.A4R4G4B4 => new(16, 0xF00, 0xF0, 0xF, 0xF000),
        SurfaceFormat.X4R4G4B4 => new(16, 0xF00, 0xF0, 0xF, 0),
        SurfaceFormat.A8 => new(8, 0, 0, 0, 0xFF),
        SurfaceFormat.P8 => new(8, 0, 0, 0, 0, Indexed: true),
        SurfaceFormat.L8 => new(8, 0xFF, 0, 0, 0),
        SurfaceFormat.A8L8 => new(16, 0xFF, 0, 0, 0xFF00),
        _ => default,
    };

    public static int BlockSize(SurfaceFormat format) => format switch
    {
        SurfaceFormat.Dxt1 => 8,
        SurfaceFormat.Dxt2 or SurfaceFormat.Dxt3 or SurfaceFormat.Dxt4 or SurfaceFormat.Dxt5 => 16,
        _ => 0,
    };

    public static bool IsCompressed(SurfaceFormat format) => BlockSize(format) != 0;

    public static int RowBytes(SurfaceFormat format, int width)
    {
        int blockSize = BlockSize(format);
        return blockSize != 0 ? System.Math.Max(1, (width + 3) / 4) * blockSize : width * Layout(format).Bytes;
    }

    public static int Rows(SurfaceFormat format, int height) => IsCompressed(format) ? System.Math.Max(1, (height + 3) / 4) : height;

    public static int LevelSize(SurfaceFormat format, int width, int height) => RowBytes(format, width) * Rows(format, height);

    public static SurfaceFormat FromPixelFormat(PixelFormat format) => format switch
    {
        PixelFormat.P8 => SurfaceFormat.P8,
        PixelFormat.R8G8B8 => SurfaceFormat.R8G8B8,
        PixelFormat.R5G6B5 or PixelFormat.DaOp => SurfaceFormat.R5G6B5,
        PixelFormat.X1R5G5B5 => SurfaceFormat.X1R5G5B5,
        PixelFormat.A4R4G4B4 or PixelFormat.DaA4 => SurfaceFormat.A4R4G4B4,
        PixelFormat.A1R5G5B5 or PixelFormat.DaA1 => SurfaceFormat.A1R5G5B5,
        PixelFormat.A8R8G8B8 or PixelFormat.DaA8 => SurfaceFormat.A8R8G8B8,
        PixelFormat.X8R8G8B8 or PixelFormat.DaOt => SurfaceFormat.X8R8G8B8,
        PixelFormat.Dxt1 => SurfaceFormat.Dxt1,
        PixelFormat.Dxt2 => SurfaceFormat.Dxt2,
        PixelFormat.Dxt3 => SurfaceFormat.Dxt3,
        PixelFormat.Dxt4 => SurfaceFormat.Dxt4,
        PixelFormat.Dxt5 => SurfaceFormat.Dxt5,
        PixelFormat.DaAa => SurfaceFormat.A8,
        PixelFormat.DaAl => SurfaceFormat.A8L8,
        _ => SurfaceFormat.Unknown,
    };

    public static PixelFormat ToPixelFormat(SurfaceFormat format) => format switch
    {
        SurfaceFormat.P8 => PixelFormat.P8,
        SurfaceFormat.R8G8B8 => PixelFormat.R8G8B8,
        SurfaceFormat.R5G6B5 => PixelFormat.R5G6B5,
        SurfaceFormat.X1R5G5B5 => PixelFormat.X1R5G5B5,
        SurfaceFormat.A4R4G4B4 => PixelFormat.A4R4G4B4,
        SurfaceFormat.A1R5G5B5 => PixelFormat.A1R5G5B5,
        SurfaceFormat.A8R8G8B8 => PixelFormat.A8R8G8B8,
        SurfaceFormat.X8R8G8B8 => PixelFormat.X8R8G8B8,
        SurfaceFormat.Dxt1 => PixelFormat.Dxt1,
        SurfaceFormat.Dxt2 => PixelFormat.Dxt2,
        SurfaceFormat.Dxt3 => PixelFormat.Dxt3,
        SurfaceFormat.Dxt4 => PixelFormat.Dxt4,
        SurfaceFormat.Dxt5 => PixelFormat.Dxt5,
        _ => PixelFormat.Unknown,
    };

    public static DxgiFormat GpuFormat(SurfaceFormat format, GraphicsDevice device) => format switch
    {
        SurfaceFormat.A8R8G8B8 => DxgiFormat.B8G8R8A8Unorm,
        SurfaceFormat.X8R8G8B8 => device.CanSample(DxgiFormat.B8G8R8X8Unorm) ? DxgiFormat.B8G8R8X8Unorm : DxgiFormat.B8G8R8A8Unorm,
        SurfaceFormat.R5G6B5 => device.CanSample(DxgiFormat.B5G6R5Unorm) ? DxgiFormat.B5G6R5Unorm : DxgiFormat.B8G8R8A8Unorm,
        SurfaceFormat.A1R5G5B5 => device.CanSample(DxgiFormat.B5G5R5A1Unorm) ? DxgiFormat.B5G5R5A1Unorm : DxgiFormat.B8G8R8A8Unorm,
        SurfaceFormat.A4R4G4B4 => device.CanSample(DxgiFormat.B4G4R4A4Unorm) ? DxgiFormat.B4G4R4A4Unorm : DxgiFormat.B8G8R8A8Unorm,
        SurfaceFormat.A8 => DxgiFormat.A8Unorm,
        SurfaceFormat.Dxt1 => DxgiFormat.BC1Unorm,
        SurfaceFormat.Dxt2 or SurfaceFormat.Dxt3 => DxgiFormat.BC2Unorm,
        SurfaceFormat.Dxt4 or SurfaceFormat.Dxt5 => DxgiFormat.BC3Unorm,
        _ => DxgiFormat.B8G8R8A8Unorm,
    };

    public static bool SameBytes(SurfaceFormat format, DxgiFormat gpuFormat) => format switch
    {
        SurfaceFormat.A8R8G8B8 => true,
        SurfaceFormat.X8R8G8B8 => true,
        SurfaceFormat.R5G6B5 => gpuFormat == DxgiFormat.B5G6R5Unorm,
        SurfaceFormat.A1R5G5B5 => gpuFormat == DxgiFormat.B5G5R5A1Unorm,
        SurfaceFormat.A4R4G4B4 => gpuFormat == DxgiFormat.B4G4R4A4Unorm,
        SurfaceFormat.A8 => true,
        _ => IsCompressed(format) && gpuFormat != DxgiFormat.B8G8R8A8Unorm,
    };
}
