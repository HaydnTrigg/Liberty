using System.Numerics;
using Liberty.Graphics.Interop;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics;

public enum PixelFormat : uint
{
    Unknown,
    P8,
    R8G8B8,
    R5G6B5,
    X1R5G5B5,
    A4R4G4B4,
    A1R5G5B5,
    A8R8G8B8,
    X8R8G8B8,
    X4R4G4B4,
    A8,
    L8,
    A8L8,
    Dxt1,
    Dxt2,
    Dxt3,
    Dxt4,
    Dxt5,
}

public static class PixelFormats
{
    public static int Bits(this PixelFormat format) => format.Layout().Bits;

    public static int AlphaBits(this PixelFormat format) => format == PixelFormat.Dxt1 ? 1 : BitOperations.PopCount(format.Layout().AlphaMask);

    public static bool HasAlpha(this PixelFormat format) => format.AlphaBits() != 0 || format is >= PixelFormat.Dxt2 and <= PixelFormat.Dxt5;

    public static bool IsCompressed(this PixelFormat format) => format.BlockSize() != 0;

    internal static PixelLayout Layout(this PixelFormat format) => format switch
    {
        PixelFormat.R8G8B8 => new(24, 0xFF0000, 0xFF00, 0xFF, 0),
        PixelFormat.A8R8G8B8 => new(32, 0xFF0000, 0xFF00, 0xFF, 0xFF000000),
        PixelFormat.X8R8G8B8 => new(32, 0xFF0000, 0xFF00, 0xFF, 0),
        PixelFormat.R5G6B5 => new(16, 0xF800, 0x7E0, 0x1F, 0),
        PixelFormat.X1R5G5B5 => new(16, 0x7C00, 0x3E0, 0x1F, 0),
        PixelFormat.A1R5G5B5 => new(16, 0x7C00, 0x3E0, 0x1F, 0x8000),
        PixelFormat.A4R4G4B4 => new(16, 0xF00, 0xF0, 0xF, 0xF000),
        PixelFormat.X4R4G4B4 => new(16, 0xF00, 0xF0, 0xF, 0),
        PixelFormat.A8 => new(8, 0, 0, 0, 0xFF),
        PixelFormat.P8 => new(8, 0, 0, 0, 0, Indexed: true),
        PixelFormat.L8 => new(8, 0xFF, 0, 0, 0),
        PixelFormat.A8L8 => new(16, 0xFF, 0, 0, 0xFF00),
        _ => default,
    };

    internal static int BlockSize(this PixelFormat format) => format switch
    {
        PixelFormat.Dxt1 => 8,
        PixelFormat.Dxt2 or PixelFormat.Dxt3 or PixelFormat.Dxt4 or PixelFormat.Dxt5 => 16,
        _ => 0,
    };

    internal static int RowBytes(this PixelFormat format, int width)
    {
        int blockSize = format.BlockSize();
        return blockSize != 0 ? System.Math.Max(1, (width + 3) / 4) * blockSize : width * format.Layout().Bytes;
    }

    internal static int Rows(this PixelFormat format, int height) => format.IsCompressed() ? System.Math.Max(1, (height + 3) / 4) : height;

    internal static int LevelSize(this PixelFormat format, int width, int height) => format.RowBytes(width) * format.Rows(height);

    internal static DxgiFormat GpuFormat(this PixelFormat format, GraphicsDevice device) => format switch
    {
        PixelFormat.A8R8G8B8 => DxgiFormat.B8G8R8A8Unorm,
        PixelFormat.X8R8G8B8 => device.CanSample(DxgiFormat.B8G8R8X8Unorm) ? DxgiFormat.B8G8R8X8Unorm : DxgiFormat.B8G8R8A8Unorm,
        PixelFormat.R5G6B5 => device.CanSample(DxgiFormat.B5G6R5Unorm) ? DxgiFormat.B5G6R5Unorm : DxgiFormat.B8G8R8A8Unorm,
        PixelFormat.A1R5G5B5 => device.CanSample(DxgiFormat.B5G5R5A1Unorm) ? DxgiFormat.B5G5R5A1Unorm : DxgiFormat.B8G8R8A8Unorm,
        PixelFormat.A4R4G4B4 => device.CanSample(DxgiFormat.B4G4R4A4Unorm) ? DxgiFormat.B4G4R4A4Unorm : DxgiFormat.B8G8R8A8Unorm,
        PixelFormat.A8 => DxgiFormat.A8Unorm,
        PixelFormat.Dxt1 => DxgiFormat.BC1Unorm,
        PixelFormat.Dxt2 or PixelFormat.Dxt3 => DxgiFormat.BC2Unorm,
        PixelFormat.Dxt4 or PixelFormat.Dxt5 => DxgiFormat.BC3Unorm,
        _ => DxgiFormat.B8G8R8A8Unorm,
    };

    internal static bool SameBytes(this PixelFormat format, DxgiFormat gpuFormat) => format switch
    {
        PixelFormat.A8R8G8B8 => true,
        PixelFormat.X8R8G8B8 => true,
        PixelFormat.R5G6B5 => gpuFormat == DxgiFormat.B5G6R5Unorm,
        PixelFormat.A1R5G5B5 => gpuFormat == DxgiFormat.B5G5R5A1Unorm,
        PixelFormat.A4R4G4B4 => gpuFormat == DxgiFormat.B4G4R4A4Unorm,
        PixelFormat.A8 => true,
        _ => format.IsCompressed() && gpuFormat != DxgiFormat.B8G8R8A8Unorm,
    };
}
