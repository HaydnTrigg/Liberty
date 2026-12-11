using System;

namespace Liberty.Platform.Interop;

public static unsafe class Com
{
    public const int QueryInterfaceSlot = 0;

    public const int ReleaseSlot = 2;

    public static int QueryInterface(nint instance, Guid* iid, nint* result) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(instance, QueryInterfaceSlot))(instance, iid, result);

    public static void Release(nint instance) =>
        ((delegate* unmanaged[Stdcall]<nint, uint>)Method(instance, ReleaseSlot))(instance);

    public static void FreeTaskMemory(void* memory) => Ole32.CoTaskMemFree(memory);

    public static void* Method(nint instance, int slot) => (*(void***)instance)[slot];

    public static T? Wrap<T>(nint pointer) where T : ComObject, IComObject<T> => pointer == 0 ? null : T.Wrap(pointer);

    public static T? Create<T>(Guid classId, ClassContext context = ClassContext.InprocServer) where T : ComObject, IComObject<T>
    {
        Guid iid = T.Iid;
        void* result = null;
        int status = Ole32.CoCreateInstance(&classId, null, context, &iid, &result);
        return HResult.Check(status, $"CoCreateInstance({classId}, {typeof(T).Name})") ? Wrap<T>((nint)result) : null;
    }
}

public interface IComObject<TSelf> where TSelf : ComObject, IComObject<TSelf>
{
    static abstract Guid Iid { get; }

    static abstract TSelf Wrap(nint pointer);
}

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

public sealed class Unknown(nint pointer) : ComObject(pointer), IComObject<Unknown>
{
    public static Guid Iid { get; } = new("00000000-0000-0000-c000-000000000046");

    public static Unknown Wrap(nint pointer) => new(pointer);
}
