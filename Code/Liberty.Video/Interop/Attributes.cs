using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class Attributes(nint pointer) : ComObject(pointer)
{
    private const int GetUInt32Slot = 7;
    private const int GetUInt64Slot = 8;
    private const int SetUInt32Slot = 21;
    private const int SetGuidSlot = 24;

    public bool TryGetUInt32(Guid key, out uint value) => TryGet(GetUInt32Slot, key, out value);

    public bool TryGetUInt64(Guid key, out ulong value) => TryGet(GetUInt64Slot, key, out value);

    public void SetUInt32(Guid key, uint value) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, uint, int>)Method(SetUInt32Slot))(Pointer, &key, value);

    public void SetGuid(Guid key, Guid value) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, int>)Method(SetGuidSlot))(Pointer, &key, &value);

    private bool TryGet<T>(int slot, Guid key, out T value) where T : unmanaged
    {
        T read;
        bool found = ((delegate* unmanaged[Stdcall]<nint, Guid*, T*, int>)Method(slot))(Pointer, &key, &read) >= 0;
        value = found ? read : default;
        return found;
    }
}
