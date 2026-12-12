using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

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
