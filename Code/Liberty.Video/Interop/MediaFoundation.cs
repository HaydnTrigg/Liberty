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
