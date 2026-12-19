using System;
using System.Runtime.InteropServices;

namespace Liberty.Video.Interop;

internal static partial class MediaFoundation
{
    private const uint Version = 0x00020070;

    private const uint StartupFull = 0;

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

    public static void Check(int result, string call)
    {
        if (result < 0)
        {
            throw new MovieException($"{call} failed (0x{result:X8})");
        }
    }

    public static void Startup() => Check(MFStartup(Version, StartupFull), nameof(MFStartup));

    public static Attributes CreateAttributes()
    {
        Check(MFCreateAttributes(out nint attributes, 1), nameof(MFCreateAttributes));
        return new Attributes(attributes);
    }

    public static Attributes CreateMediaType()
    {
        Check(MFCreateMediaType(out nint mediaType), nameof(MFCreateMediaType));
        return new Attributes(mediaType);
    }

    public static SourceReader CreateSourceReader(string url, Attributes attributes)
    {
        Check(MFCreateSourceReaderFromURL(url, attributes.Pointer, out nint reader), nameof(MFCreateSourceReaderFromURL));
        return new SourceReader(reader);
    }

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int MFShutdown();

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFStartup(uint version, uint flags);

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateAttributes(out nint attributes, uint initialSize);

    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateMediaType(out nint mediaType);

    [LibraryImport("mfreadwrite.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateSourceReaderFromURL(string url, nint attributes, out nint reader);
}
