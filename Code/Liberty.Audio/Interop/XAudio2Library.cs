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

    public const float MinFrequencyRatio = 1.0f / 1024.0f;

    public const float MaxFrequencyRatio = 4.0f;

    public static XAudio2? Create()
    {
        nint created = 0;
        return HResult.Check(XAudio2Create(&created, 0, DefaultProcessor), "XAudio2Create") ? Com.Wrap<XAudio2>(created) : null;
    }

    public static Unknown? CreateReverb()
    {
        nint created = 0;
        return HResult.Check(CreateAudioReverb(&created), "CreateAudioReverb") ? Com.Wrap<Unknown>(created) : null;
    }

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int XAudio2Create(nint* xaudio2, uint flags, uint processor);

    [LibraryImport(Dll)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CreateAudioReverb(nint* effect);
}
