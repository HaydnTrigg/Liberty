using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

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
