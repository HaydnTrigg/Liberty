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
    R32Float = 41,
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

public sealed unsafe class IDXGIDevice(nint pointer) : ComObject(pointer), IComObject<IDXGIDevice>
{
    public static Guid Iid { get; } = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

    public static IDXGIDevice Wrap(nint pointer) => new(pointer);

    public int GetAdapter(out IDXGIAdapter? adapter)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(7))(Pointer, &created);
        adapter = Com.Wrap<IDXGIAdapter>(created);
        return result;
    }
}

public sealed unsafe class IDXGIAdapter(nint pointer) : ComObject(pointer), IComObject<IDXGIAdapter>
{
    public static Guid Iid { get; } = new("2411e7e1-12ac-4ccf-bd14-9798e8534dc0");

    public static IDXGIAdapter Wrap(nint pointer) => new(pointer);

    public int GetParent<T>(out T? parent) where T : ComObject, IComObject<T>
    {
        Guid iid = T.Iid;
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(6))(Pointer, &iid, &created);
        parent = Com.Wrap<T>(created);
        return result;
    }

    public int EnumOutputs(uint index, out IDXGIOutput? output)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(7))(Pointer, index, &created);
        output = Com.Wrap<IDXGIOutput>(created);
        return result;
    }
}

public sealed unsafe class IDXGIOutput(nint pointer) : ComObject(pointer), IComObject<IDXGIOutput>
{
    public static Guid Iid { get; } = new("ae02eedb-c735-4690-8d52-5a8dc20213aa");

    public static IDXGIOutput Wrap(nint pointer) => new(pointer);

    public ModeDescription[]? GetDisplayModeList(DxgiFormat format, uint flags)
    {
        uint count = 0;
        if (((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint, uint*, ModeDescription*, int>)Method(8))(Pointer, format, flags, &count, null) < 0 ||
            count == 0)
        {
            return null;
        }
        ModeDescription[] modes = new ModeDescription[count];
        fixed (ModeDescription* list = modes)
        {
            if (((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint, uint*, ModeDescription*, int>)Method(8))(Pointer, format, flags, &count, list) < 0)
            {
                return null;
            }
        }
        return count < modes.Length ? modes[..(int)count] : modes;
    }
}

public sealed unsafe class IDXGIFactory2(nint pointer) : ComObject(pointer), IComObject<IDXGIFactory2>
{
    public static Guid Iid { get; } = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");

    public static IDXGIFactory2 Wrap(nint pointer) => new(pointer);

    public const uint NoWindowChanges = 0x1;

    public const uint NoAltEnter = 0x2;

    public void MakeWindowAssociation(nint window, uint flags) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, int>)Method(8))(Pointer, window, flags);

    public int CreateSwapChainForHwnd(ComObject device, nint window, in SwapChainDescription description, out IDXGISwapChain1? swapChain)
    {
        nint created = 0;
        int result;
        fixed (SwapChainDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, nint, nint, SwapChainDescription*, void*, void*, nint*, int>)Method(15))(
                Pointer, device.Pointer, window, values, null, null, &created);
        }
        swapChain = Com.Wrap<IDXGISwapChain1>(created);
        return result;
    }
}

public sealed unsafe class IDXGISwapChain1(nint pointer) : ComObject(pointer), IComObject<IDXGISwapChain1>
{
    public static Guid Iid { get; } = new("790a45f7-0d42-4876-983a-0a55cfe6f4aa");

    public static IDXGISwapChain1 Wrap(nint pointer) => new(pointer);

    public const int ErrorDeviceRemoved = unchecked((int)0x887A0005);

    public const int ErrorDeviceReset = unchecked((int)0x887A0007);

    public int Present(uint syncInterval, uint flags) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Method(8))(Pointer, syncInterval, flags);

    public int GetBuffer<T>(uint index, out T? surface) where T : ComObject, IComObject<T>
    {
        Guid iid = T.Iid;
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, uint, Guid*, nint*, int>)Method(9))(Pointer, index, &iid, &created);
        surface = Com.Wrap<T>(created);
        return result;
    }

    public int ResizeBuffers(uint count, uint width, uint height, DxgiFormat format, uint flags) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, uint, DxgiFormat, uint, int>)Method(13))(Pointer, count, width, height, format, flags);
}
