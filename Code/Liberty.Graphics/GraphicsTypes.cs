using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics;

public enum GraphicsResult
{
    Ok = 0,
    Failed = -1,
    Invalid = -2,
    Unsupported = -3,
    FileError = -6,
    NotImplemented = -7,
    NotFound = -8,
}

[StructLayout(LayoutKind.Sequential)]
public struct BuffersInfo
{
    public uint Adapter;
    public uint RefreshRate;
    public uint Width;
    public uint Height;

    public uint Format;

    public uint DepthBits;
    public uint StencilBits;

    public uint PresentationInterval;
    public uint BufferCount;
    public byte Flip;
    public byte Fullscreen;
    private byte unused0;
    private byte unused1;
}

[StructLayout(LayoutKind.Sequential)]
public struct DisplayMode
{
    public uint Index;
    public uint Width;
    public uint Height;
    public uint RefreshRate;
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
    Point = 1,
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

[StructLayout(LayoutKind.Sequential)]
public unsafe partial struct LockedLevel
{
    public uint Width;
    public uint Height;
    public uint Pitch;
    public void* Pixels;
    public PixelFormat PixelFormat;
}

[StructLayout(LayoutKind.Sequential)]
public struct DdsInfo
{
    public uint Width;
    public uint Height;
    public uint Depth;
    public uint MipLevels;
    public uint Format;
    public uint ResourceType;
    public uint ImageFileFormat;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe partial struct VertexAcquire
{
    public uint VertexBuffer;
    public uint VertexFormat;
    public uint Offset;
    public void* Data;
}

[StructLayout(LayoutKind.Sequential)]
public struct PixelRectangle
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}
