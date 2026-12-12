using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class Sample(nint pointer) : ComObject(pointer), IComObject<Sample>
{
    public static Guid Iid => new("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4");

    public static Sample Wrap(nint pointer) => new(pointer);

    private const int ConvertToContiguousBufferSlot = 41;

    public int ConvertToContiguousBuffer(out MediaBuffer? buffer)
    {
        nint converted = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(ConvertToContiguousBufferSlot))(Pointer, &converted);
        buffer = Com.Wrap<MediaBuffer>(converted);
        return result;
    }
}
