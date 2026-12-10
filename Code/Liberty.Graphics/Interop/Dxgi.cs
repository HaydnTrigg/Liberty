using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public enum DxgiFormat : uint
{
    Unknown = 0,
    R32G32B32A32Float = 2,
    R32G32B32Float = 6,
    R16G16B16A16Unorm = 11,
    R32G32Float = 16,
    R8G8B8A8Unorm = 28,
    R8G8B8A8Uint = 30,
    R32Float = 41,
    R32Uint = 42,
    D24UnormS8Uint = 45,
    R16Uint = 57,
    A8Unorm = 65,
    BC1Unorm = 71,
    BC2Unorm = 74,
    BC3Unorm = 77,
    B5G6R5Unorm = 85,
    B5G5R5A1Unorm = 86,
    B8G8R8A8Unorm = 87,
    B8G8R8X8Unorm = 88,
    B4G4R4A4Unorm = 115,
}

[StructLayout(LayoutKind.Sequential)]
public struct Rational
{
    public uint Numerator;
    public uint Denominator;
}

[StructLayout(LayoutKind.Sequential)]
public struct ModeDescription
{
    public uint Width;
    public uint Height;
    public Rational RefreshRate;
    public DxgiFormat Format;
    public uint ScanlineOrdering;
    public uint Scaling;
}

[StructLayout(LayoutKind.Sequential)]
public struct SwapChainDescription
{
    public uint Width;
    public uint Height;
    public DxgiFormat Format;
    public int Stereo;
    public SampleDescription SampleDesc;
    public uint BufferUsage;
    public uint BufferCount;
    public uint Scaling;
    public uint SwapEffect;
    public uint AlphaMode;
    public uint Flags;

    public const uint UsageRenderTargetOutput = 0x20;

    public const uint ScalingNone = 1;

    public const uint SwapEffectFlipDiscard = 4;
}

public unsafe struct IDXGIDevice : IComInterface
{
    public static Guid Iid { get; } = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int GetAdapter(IDXGIAdapter** adapter) =>
        ((delegate* unmanaged[Stdcall]<void*, IDXGIAdapter**, int>)vtable[7])(Self, adapter);
}

public unsafe struct IDXGIAdapter : IComInterface
{
    public static Guid Iid { get; } = new("2411e7e1-12ac-4ccf-bd14-9798e8534dc0");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int GetParent(Guid* iid, void** parent) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)vtable[6])(Self, iid, parent);

    public int EnumOutputs(uint index, IDXGIOutput** output) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, IDXGIOutput**, int>)vtable[7])(Self, index, output);

    public const int ErrorNotFound = unchecked((int)0x887A0002);
}

public unsafe struct IDXGIOutput : IComInterface
{
    public static Guid Iid { get; } = new("ae02eedb-c735-4690-8d52-5a8dc20213aa");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int GetDisplayModeList(DxgiFormat format, uint flags, uint* count, ModeDescription* modes) =>
        ((delegate* unmanaged[Stdcall]<void*, DxgiFormat, uint, uint*, ModeDescription*, int>)vtable[8])(Self, format, flags, count, modes);
}

public unsafe struct IDXGIFactory2 : IComInterface
{
    public static Guid Iid { get; } = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int MakeWindowAssociation(nint window, uint flags) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, uint, int>)vtable[8])(Self, window, flags);

    public int CreateSwapChainForHwnd(void* device, nint window, SwapChainDescription* description, void* fullscreenDescription,
        void* restrictToOutput, IDXGISwapChain1** swapChain) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, nint, SwapChainDescription*, void*, void*, IDXGISwapChain1**, int>)vtable[15])(
            Self, device, window, description, fullscreenDescription, restrictToOutput, swapChain);

    public const uint NoWindowChanges = 0x1;

    public const uint NoAltEnter = 0x2;
}

public unsafe struct IDXGISwapChain1 : IComInterface
{
    public static Guid Iid { get; } = new("790a45f7-0d42-4876-983a-0a55cfe6f4aa");

    private readonly void** vtable;

    private void* Self => Unsafe.AsPointer(ref this);

    public int Present(uint syncInterval, uint flags) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, int>)vtable[8])(Self, syncInterval, flags);

    public int GetBuffer(uint index, Guid* iid, void** surface) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, Guid*, void**, int>)vtable[9])(Self, index, iid, surface);

    public int ResizeBuffers(uint count, uint width, uint height, DxgiFormat format, uint flags) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, uint, DxgiFormat, uint, int>)vtable[13])(Self, count, width, height, format, flags);

    public const int StatusOccluded = 0x087A0001;

    public const int ErrorDeviceRemoved = unchecked((int)0x887A0005);

    public const int ErrorDeviceReset = unchecked((int)0x887A0007);
}
