using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[Flags]
public enum ClassContext : uint
{
    InprocServer = 0x1,
    InprocHandler = 0x2,
    LocalServer = 0x4,
    RemoteServer = 0x10,
    All = InprocServer | InprocHandler | LocalServer | RemoteServer,
}

public interface IComObject<TSelf> where TSelf : ComObject, IComObject<TSelf>
{
    static abstract Guid Iid { get; }

    static abstract TSelf Wrap(nint pointer);
}

public sealed class Unknown(nint pointer) : ComObject(pointer), IComObject<Unknown>
{
    public static Guid Iid { get; } = new("00000000-0000-0000-c000-000000000046");

    public static Unknown Wrap(nint pointer) => new(pointer);
}

public static class HResult
{
    public const int Ok = 0;

    public const int Fail = unchecked((int)0x80004005);

    public static bool Check(int result, string what, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (result >= 0)
        {
            return true;
        }
        Log.Error($"{what} failed: 0x{result:X8}", file, line);
        return false;
    }
}

public static unsafe partial class Com
{
    public const int QueryInterfaceSlot = 0;

    public const int ReleaseSlot = 2;

    public static int QueryInterface(nint instance, Guid* iid, nint* result) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(instance, QueryInterfaceSlot))(instance, iid, result);

    public static void Release(nint instance) =>
        ((delegate* unmanaged[Stdcall]<nint, uint>)Method(instance, ReleaseSlot))(instance);

    [LibraryImport("ole32.dll", EntryPoint = "CoTaskMemFree")]
    public static partial void FreeTaskMemory(void* memory);

    public static void* Method(nint instance, int slot) => (*(void***)instance)[slot];

    public static T? Wrap<T>(nint pointer) where T : ComObject, IComObject<T> => pointer == 0 ? null : T.Wrap(pointer);

    public static T? Create<T>(Guid classId, ClassContext context = ClassContext.InprocServer) where T : ComObject, IComObject<T>
    {
        Guid iid = T.Iid;
        void* result = null;
        int status = CoCreateInstance(&classId, null, context, &iid, &result);
        return HResult.Check(status, $"CoCreateInstance({classId}, {typeof(T).Name})") ? Wrap<T>((nint)result) : null;
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* classId, void* outer, ClassContext context, Guid* iid, void** result);
}
