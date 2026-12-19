using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class SourceReader(nint pointer) : ComObject(pointer)
{
    private const int SetStreamSelectionSlot = 4;
    private const int GetCurrentMediaTypeSlot = 6;
    private const int SetCurrentMediaTypeSlot = 7;
    private const int ReadSampleSlot = 9;

    public bool Select(ReaderStream stream, bool selected) =>
        ((delegate* unmanaged[Stdcall]<nint, ReaderStream, int, int>)Method(SetStreamSelectionSlot))(Pointer, stream, selected ? 1 : 0) >= 0;

    public Attributes GetCurrentMediaType(ReaderStream stream)
    {
        nint type;
        MediaFoundation.Check(((delegate* unmanaged[Stdcall]<nint, ReaderStream, nint*, int>)Method(GetCurrentMediaTypeSlot))(Pointer, stream, &type), nameof(GetCurrentMediaType));
        return new Attributes(type);
    }

    public bool SetCurrentMediaType(ReaderStream stream, Attributes mediaType) =>
        ((delegate* unmanaged[Stdcall]<nint, ReaderStream, void*, nint, int>)Method(SetCurrentMediaTypeSlot))(Pointer, stream, null, mediaType.Pointer) >= 0;

    public Sample? ReadSample(ReaderStream stream, out ReaderFlags flags, out TimeSpan time)
    {
        uint actual;
        ReaderFlags read;
        long timestamp;
        nint sample;
        int result = ((delegate* unmanaged[Stdcall]<nint, ReaderStream, uint, uint*, ReaderFlags*, long*, nint*, int>)Method(ReadSampleSlot))(
            Pointer, stream, 0, &actual, &read, &timestamp, &sample);
        MediaFoundation.Check(result, nameof(ReadSample));
        if (read.HasFlag(ReaderFlags.Error))
        {
            throw new MovieException("the reader reported a stream error");
        }
        flags = read;
        time = TimeSpan.FromTicks(timestamp);
        return sample == 0 ? null : new Sample(sample);
    }
}
