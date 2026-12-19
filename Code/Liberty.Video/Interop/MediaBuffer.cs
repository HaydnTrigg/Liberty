using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class MediaBuffer(nint pointer) : ComObject(pointer)
{
    private const int LockSlot = 3;
    private const int UnlockSlot = 4;

    public ReadOnlySpan<byte> Lock()
    {
        byte* data;
        uint length;
        MediaFoundation.Check(((delegate* unmanaged[Stdcall]<nint, byte**, uint*, uint*, int>)Method(LockSlot))(Pointer, &data, null, &length), nameof(Lock));
        return new ReadOnlySpan<byte>(data, (int)length);
    }

    public void Unlock() => ((delegate* unmanaged[Stdcall]<nint, int>)Method(UnlockSlot))(Pointer);
}
