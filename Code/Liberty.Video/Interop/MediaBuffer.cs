using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class MediaBuffer(nint pointer) : ComObject(pointer), IComObject<MediaBuffer>
{
    public static Guid Iid => new("045fa593-8799-42b8-bc8d-8968c6453507");

    public static MediaBuffer Wrap(nint pointer) => new(pointer);

    private const int LockSlot = 3;
    private const int UnlockSlot = 4;

    public bool Read(BufferReader read)
    {
        byte* data = null;
        uint maxLength = 0;
        uint length = 0;
        if (((delegate* unmanaged[Stdcall]<nint, byte**, uint*, uint*, int>)Method(LockSlot))(Pointer, &data, &maxLength, &length) < 0)
        {
            return false;
        }
        try
        {
            read(new ReadOnlySpan<byte>(data, (int)length));
        }
        finally
        {
            ((delegate* unmanaged[Stdcall]<nint, int>)Method(UnlockSlot))(Pointer);
        }
        return true;
    }
}
