using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class Sample(nint pointer) : ComObject(pointer)
{
    private const int ConvertToContiguousBufferSlot = 41;

    public MediaBuffer ToContiguousBuffer()
    {
        nint buffer;
        MediaFoundation.Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(ConvertToContiguousBufferSlot))(Pointer, &buffer), nameof(ToContiguousBuffer));
        return new MediaBuffer(buffer);
    }
}
