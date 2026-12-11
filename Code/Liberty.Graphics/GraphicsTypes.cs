using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics;

public enum GraphicsResult
{
    Ok = 0,
    Failed = -1,
    Invalid = -2,
    FileError = -6,
    NotImplemented = -7,
    NotFound = -8,
}

[StructLayout(LayoutKind.Sequential)]
public struct BuffersInfo
{
    public uint Adapter;
    public uint Width;
    public uint Height;

    public uint Format;

    public uint DepthBits;
    public uint StencilBits;

    public uint PresentationInterval;
    public uint BufferCount;
    public bool Flip;
    public bool Fullscreen;
}

[StructLayout(LayoutKind.Sequential)]
public struct DisplayMode
{
    public uint Width;
    public uint Height;
    public PixelFormat PixelFormat;
}

[StructLayout(LayoutKind.Sequential)]
public struct Light
{
    public LightType Type;
    public Vector4 Diffuse;
    public Vector4 Specular;
    public Vector4 Ambient;
    public Vector3 Position;
    public Vector3 Direction;
    public float Range;
    public float Falloff;
    public float Attenuation0;
    public float Attenuation1;
    public float Attenuation2;
    public float Theta;
    public float Phi;
}

public enum LightType : uint
{
    Spot = 2,
    Directional = 3,
}

[StructLayout(LayoutKind.Sequential)]
public struct Material
{
    public Vector4 Diffuse;
    public Vector4 Ambient;
    public Vector4 Specular;
    public Vector4 Emissive;
    public float Power;
}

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

[StructLayout(LayoutKind.Sequential)]
public struct DdsInfo
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public uint Format;
    public uint ImageFileFormat;
}

public struct VertexAcquire
{
    public uint VertexBuffer;
    public VertexFormat VertexFormat;
    public uint Offset;

    public Memory<byte> Data;

    public readonly Span<T> Locked<T>(int count) where T : unmanaged => VertexMemory.As<T>(Data, count);
}

public static class VertexMemory
{
    public static Span<T> As<T>(Memory<byte> locked, int count) where T : unmanaged => MemoryMarshal.Cast<byte, T>(locked.Span)[..count];
}

[StructLayout(LayoutKind.Sequential)]
public struct PixelRectangle
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}
