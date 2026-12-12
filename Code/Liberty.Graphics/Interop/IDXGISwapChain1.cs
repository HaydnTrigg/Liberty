using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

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
