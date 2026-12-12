using System;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal sealed unsafe class SourceReader(nint pointer) : ComObject(pointer), IComObject<SourceReader>
{
    public static Guid Iid => new("70ae66f2-c809-4e4f-8915-bdcb406b7993");

    public static SourceReader Wrap(nint pointer) => new(pointer);

    private const int SetStreamSelectionSlot = 4;
    private const int GetCurrentMediaTypeSlot = 6;
    private const int SetCurrentMediaTypeSlot = 7;
    private const int ReadSampleSlot = 9;

    public int SetStreamSelection(uint stream, bool selected) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, int, int>)Method(SetStreamSelectionSlot))(Pointer, stream, selected ? 1 : 0);

    public int GetCurrentMediaType(uint stream, out Attributes? mediaType)
    {
        nint type = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(GetCurrentMediaTypeSlot))(Pointer, stream, &type);
        mediaType = Com.Wrap<Attributes>(type);
        return result;
    }

    public int SetCurrentMediaType(uint stream, Attributes mediaType) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, void*, nint, int>)Method(SetCurrentMediaTypeSlot))(Pointer, stream, null, mediaType.Pointer);

    public int ReadSample(uint stream, out uint actualStream, out uint flags, out long time, out Sample? sample)
    {
        uint actual = 0;
        uint readFlags = 0;
        long timestamp = 0;
        nint read = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, uint, uint, uint*, uint*, long*, nint*, int>)Method(ReadSampleSlot))(
            Pointer, stream, 0, &actual, &readFlags, &timestamp, &read);
        actualStream = actual;
        flags = readFlags;
        time = timestamp;
        sample = Com.Wrap<Sample>(read);
        return result;
    }
}
