using System;

namespace Liberty.Graphics;

public struct LockedLevel
{
    public uint Height;
    public uint Pitch;
    public byte[] Pixels;
    public PixelFormat PixelFormat;

    public readonly Span<byte> Bytes
    {
        get
        {
            uint rows = PixelFormat >= PixelFormat.Dxt1 ? (Height + 3) / 4 : Height;
            return Pixels.AsSpan(0, (int)(Pitch * rows));
        }
    }
}
