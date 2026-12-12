using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class Attributes(nint pointer) : ComObject(pointer), IComObject<Attributes>
{
    public static Guid Iid => new("2cd2d921-c447-44a7-a13c-4adabfc247e3");

    public static Attributes Wrap(nint pointer) => new(pointer);

    private const int GetUInt32Slot = 7;
    private const int GetUInt64Slot = 8;
    private const int SetUInt32Slot = 21;
    private const int SetGuidSlot = 24;

    public int GetUInt32(in Guid key, out uint value)
    {
        value = 0;
        fixed (Guid* keyPointer = &key)
        fixed (uint* valuePointer = &value)
        {
            return ((delegate* unmanaged[Stdcall]<nint, Guid*, uint*, int>)Method(GetUInt32Slot))(Pointer, keyPointer, valuePointer);
        }
    }

    public int GetUInt64(in Guid key, out ulong value)
    {
        value = 0;
        fixed (Guid* keyPointer = &key)
        fixed (ulong* valuePointer = &value)
        {
            return ((delegate* unmanaged[Stdcall]<nint, Guid*, ulong*, int>)Method(GetUInt64Slot))(Pointer, keyPointer, valuePointer);
        }
    }

    public void SetUInt32(in Guid key, uint value)
    {
        fixed (Guid* keyPointer = &key)
        {
            ((delegate* unmanaged[Stdcall]<nint, Guid*, uint, int>)Method(SetUInt32Slot))(Pointer, keyPointer, value);
        }
    }

    public void SetGuid(in Guid key, in Guid value)
    {
        fixed (Guid* keyPointer = &key)
        fixed (Guid* valuePointer = &value)
        {
            ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, int>)Method(SetGuidSlot))(Pointer, keyPointer, valuePointer);
        }
    }
}
