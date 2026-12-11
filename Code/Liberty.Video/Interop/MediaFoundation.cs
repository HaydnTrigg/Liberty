using System;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Video.Interop;

internal static unsafe partial class MediaFoundation
{
    public const uint Version = 0x00020070;

    public const uint StartupFull = 0;

    public const uint FirstVideoStream = 0xFFFFFFFC;

    public const uint FirstAudioStream = 0xFFFFFFFD;

    public const uint AllStreams = 0xFFFFFFFE;

    public const uint ReaderError = 0x1;

    public const uint ReaderEndOfStream = 0x2;

    public const uint ReaderCurrentMediaTypeChanged = 0x20;

    public static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");

    public static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");

    public static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");

    public static readonly Guid DefaultStride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

    public static readonly Guid AudioChannels = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");

    public static readonly Guid AudioSamplesPerSecond = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");

    public static readonly Guid AudioBitsPerSample = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

    public static readonly Guid EnableVideoProcessing = new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d");

    public static readonly Guid VideoMediaType = new("73646976-0000-0010-8000-00aa00389b71");

    public static readonly Guid AudioMediaType = new("73647561-0000-0010-8000-00aa00389b71");

    public static readonly Guid Rgb32Format = new("00000016-0000-0010-8000-00aa00389b71");

    public static readonly Guid PcmFormat = new("00000001-0000-0010-8000-00aa00389b71");

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFStartup(uint version, uint flags);

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFShutdown();

    public static int CreateAttributes(uint initialSize, out Attributes? attributes)
    {
        nint created = 0;
        int result = MFCreateAttributes(&created, initialSize);
        attributes = Com.Wrap<Attributes>(created);
        return result;
    }

    public static int CreateMediaType(out Attributes? mediaType)
    {
        nint created = 0;
        int result = MFCreateMediaType(&created);
        mediaType = Com.Wrap<Attributes>(created);
        return result;
    }

    public static int CreateSourceReaderFromUrl(string url, Attributes attributes, out SourceReader? reader)
    {
        nint created = 0;
        int result;
        fixed (char* text = url)
        {
            result = MFCreateSourceReaderFromURL(text, attributes.Pointer, &created);
        }
        reader = Com.Wrap<SourceReader>(created);
        return result;
    }

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateAttributes(nint* attributes, uint initialSize);

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateMediaType(nint* mediaType);

    [LibraryImport("mfreadwrite.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateSourceReaderFromURL(char* url, nint attributes, nint* reader);
}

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

internal delegate void BufferReader(ReadOnlySpan<byte> bytes);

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
