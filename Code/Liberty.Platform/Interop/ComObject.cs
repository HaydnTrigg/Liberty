using System;

namespace Liberty.Platform.Interop;

public abstract unsafe class ComObject : IDisposable
{
    protected ComObject(nint pointer)
    {
        Pointer = pointer;
    }

    public nint Pointer { get; private set; }

    protected void* Method(int slot) => Com.Method(Pointer, slot);

    public T? QueryInterface<T>() where T : ComObject, IComObject<T>
    {
        Guid iid = T.Iid;
        nint result = 0;
        return Com.QueryInterface(Pointer, &iid, &result) >= 0 ? Com.Wrap<T>(result) : null;
    }

    public void Dispose()
    {
        nint released = Pointer;
        Pointer = 0;
        if (released != 0)
        {
            Com.Release(released);
        }
    }
}
