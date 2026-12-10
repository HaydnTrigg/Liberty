using System;

namespace Liberty.Platform.Interop;

public interface IComInterface
{
    static abstract Guid Iid { get; }
}

public static unsafe class Com
{
    public const int QueryInterfaceSlot = 0;

    public const int AddRefSlot = 1;

    public const int ReleaseSlot = 2;

    public static void* Method(void* instance, int slot) => (*(void***)instance)[slot];

    public static int QueryInterface(void* instance, Guid* iid, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Method(instance, QueryInterfaceSlot))(instance, iid, result);

    public static uint AddRef(void* instance) =>
        ((delegate* unmanaged[Stdcall]<void*, uint>)Method(instance, AddRefSlot))(instance);

    public static uint Release(void* instance) =>
        ((delegate* unmanaged[Stdcall]<void*, uint>)Method(instance, ReleaseSlot))(instance);

    public static ComPtr<T> CreateInstance<T>(Guid classId, ClassContext context = ClassContext.InprocServer)
        where T : unmanaged, IComInterface
    {
        Guid iid = T.Iid;
        void* result = null;
        int status = Ole32.CoCreateInstance(&classId, null, context, &iid, &result);
        return HResult.Check(status, $"CoCreateInstance({classId}, {typeof(T).Name})") ? new ComPtr<T>((T*)result) : default;
    }

    public static void FreeTaskMemory(void* memory) => Ole32.CoTaskMemFree(memory);

    public static bool CheckSize<T>(int sizeX86, int sizeX64) where T : unmanaged
    {
        int expected = IntPtr.Size == 4 ? sizeX86 : sizeX64;
        if (sizeof(T) == expected)
        {
            return true;
        }
        Log.Error($"{typeof(T).Name} is {sizeof(T)} bytes, the SDK's is {expected}");
        return false;
    }
}

public unsafe struct ComPtr<T> : IDisposable where T : unmanaged, IComInterface
{
    private T* pointer;

    public ComPtr(T* pointer)
    {
        this.pointer = pointer;
    }

    public readonly T* Pointer => pointer;

    public readonly bool IsNull => pointer == null;

    public readonly ComPtr<TOther> QueryInterface<TOther>() where TOther : unmanaged, IComInterface
    {
        if (pointer == null)
        {
            return default;
        }
        Guid iid = TOther.Iid;
        void* result = null;
        return Com.QueryInterface(pointer, &iid, &result) >= 0 ? new ComPtr<TOther>((TOther*)result) : default;
    }

    public readonly ComPtr<T> Copy()
    {
        if (pointer != null)
        {
            Com.AddRef(pointer);
        }
        return new ComPtr<T>(pointer);
    }

    public T* Detach()
    {
        T* result = pointer;
        pointer = null;
        return result;
    }

    public void Dispose()
    {
        T* released = Detach();
        if (released != null)
        {
            Com.Release(released);
        }
    }
}
