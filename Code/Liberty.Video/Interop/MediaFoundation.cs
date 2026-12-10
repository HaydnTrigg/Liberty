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

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFCreateAttributes(Attributes** attributes, uint initialSize);

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFCreateMediaType(Attributes** mediaType);

    [LibraryImport("mfreadwrite.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFCreateSourceReaderFromURL(char* url, Attributes* attributes, SourceReader** reader);
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct Attributes : IComInterface
{
    public void** Vtable;

    public static Guid Iid => new("2cd2d921-c447-44a7-a13c-4adabfc247e3");

    private const int GetUInt32Slot = 7;
    private const int GetUInt64Slot = 8;
    private const int SetUInt32Slot = 21;
    private const int SetGuidSlot = 24;

    public int GetUInt32(in Guid key, uint* value)
    {
        fixed (Attributes* self = &this)
        fixed (Guid* keyPointer = &key)
        {
            return ((delegate* unmanaged[Stdcall]<Attributes*, Guid*, uint*, int>)Com.Method(self, GetUInt32Slot))(self, keyPointer, value);
        }
    }

    public int GetUInt64(in Guid key, ulong* value)
    {
        fixed (Attributes* self = &this)
        fixed (Guid* keyPointer = &key)
        {
            return ((delegate* unmanaged[Stdcall]<Attributes*, Guid*, ulong*, int>)Com.Method(self, GetUInt64Slot))(self, keyPointer, value);
        }
    }

    public int SetUInt32(in Guid key, uint value)
    {
        fixed (Attributes* self = &this)
        fixed (Guid* keyPointer = &key)
        {
            return ((delegate* unmanaged[Stdcall]<Attributes*, Guid*, uint, int>)Com.Method(self, SetUInt32Slot))(self, keyPointer, value);
        }
    }

    public int SetGuid(in Guid key, in Guid value)
    {
        fixed (Attributes* self = &this)
        fixed (Guid* keyPointer = &key)
        fixed (Guid* valuePointer = &value)
        {
            return ((delegate* unmanaged[Stdcall]<Attributes*, Guid*, Guid*, int>)Com.Method(self, SetGuidSlot))(self, keyPointer, valuePointer);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SourceReader : IComInterface
{
    public void** Vtable;

    public static Guid Iid => new("70ae66f2-c809-4e4f-8915-bdcb406b7993");

    private const int SetStreamSelectionSlot = 4;
    private const int GetCurrentMediaTypeSlot = 6;
    private const int SetCurrentMediaTypeSlot = 7;
    private const int ReadSampleSlot = 9;

    public int SetStreamSelection(uint stream, bool selected)
    {
        fixed (SourceReader* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceReader*, uint, int, int>)Com.Method(self, SetStreamSelectionSlot))(
                self, stream, selected ? 1 : 0);
        }
    }

    public int GetCurrentMediaType(uint stream, Attributes** mediaType)
    {
        fixed (SourceReader* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceReader*, uint, Attributes**, int>)Com.Method(self, GetCurrentMediaTypeSlot))(
                self, stream, mediaType);
        }
    }

    public int SetCurrentMediaType(uint stream, Attributes* mediaType)
    {
        fixed (SourceReader* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceReader*, uint, void*, Attributes*, int>)Com.Method(self, SetCurrentMediaTypeSlot))(
                self, stream, null, mediaType);
        }
    }

    public int ReadSample(uint stream, uint* actualStream, uint* flags, long* time, Sample** sample)
    {
        fixed (SourceReader* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<SourceReader*, uint, uint, uint*, uint*, long*, Sample**, int>)Com.Method(self, ReadSampleSlot))(
                self, stream, 0, actualStream, flags, time, sample);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct Sample : IComInterface
{
    public void** Vtable;

    public static Guid Iid => new("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4");

    private const int ConvertToContiguousBufferSlot = 41;

    public int ConvertToContiguousBuffer(MediaBuffer** buffer)
    {
        fixed (Sample* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<Sample*, MediaBuffer**, int>)Com.Method(self, ConvertToContiguousBufferSlot))(self, buffer);
        }
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MediaBuffer : IComInterface
{
    public void** Vtable;

    public static Guid Iid => new("045fa593-8799-42b8-bc8d-8968c6453507");

    private const int LockSlot = 3;
    private const int UnlockSlot = 4;

    public int Lock(byte** data, uint* maxLength, uint* currentLength)
    {
        fixed (MediaBuffer* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<MediaBuffer*, byte**, uint*, uint*, int>)Com.Method(self, LockSlot))(
                self, data, maxLength, currentLength);
        }
    }

    public int Unlock()
    {
        fixed (MediaBuffer* self = &this)
        {
            return ((delegate* unmanaged[Stdcall]<MediaBuffer*, int>)Com.Method(self, UnlockSlot))(self);
        }
    }
}
