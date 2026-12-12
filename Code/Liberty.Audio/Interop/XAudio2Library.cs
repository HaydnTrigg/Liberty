using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Audio.Interop;

internal static unsafe partial class XAudio2Library
{
    private const string Dll = "xaudio2_9.dll";

    public const uint DefaultProcessor = 1;

    public const uint EndOfStream = 0x0040;

    public const uint VoiceNoSamplesPlayed = 0x0100;

    public const uint LoopInfinite = 255;

    public const uint DefaultSampleRate = 0;

    public const int GameEffectsCategory = 6;

    public const int MaxAudioChannels = 64;

    public static int Create(uint flags, uint processor, out XAudio2? engine)
    {
        nint created = 0;
        int result = XAudio2Create(&created, flags, processor);
        engine = Com.Wrap<XAudio2>(created);
        return result;
    }

    public static int CreateReverb(out Unknown? effect)
    {
        nint created = 0;
        int result = CreateAudioReverb(&created);
        effect = Com.Wrap<Unknown>(created);
        return result;
    }

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int XAudio2Create(nint* xaudio2, uint flags, uint processor);

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CreateAudioReverb(nint* effect);
}
