using System;

namespace Liberty.Video;

public sealed class MovieFrame
{
    internal const int BytesPerPixel = 4;

    public static readonly MovieFrame None = new(0, 0);

    internal MovieFrame(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = GC.AllocateArray<byte>(Stride * height, pinned: true);
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }

    public int Stride => Width * BytesPerPixel;

    public TimeSpan Time { get; internal set; }
}
