using System;
using System.Threading;
using Liberty.Audio.Interop;
using Liberty.Platform.Interop;

namespace Liberty.Audio;

internal sealed class AudioEngine
{
    private static readonly Lock Sync = new();
    private static AudioEngine? shared;
    private static int references;

    private XAudio2? xaudio2;
    private MasteringVoice? mastering;
    private XAudio2Voice? reverb;
    private readonly byte[] x3dInstance = new byte[X3DAudio.HandleSize];

    private AudioEngine()
    {
    }

    public int OutputChannels { get; private set; }

    public uint ChannelMask { get; private set; }

    internal XAudio2Voice Master => mastering!;

    internal XAudio2Voice? ReverbReturn => reverb;

    internal ReadOnlySpan<byte> X3DInstance => x3dInstance;

    public static AudioEngine? Acquire()
    {
        lock (Sync)
        {
            if (shared == null)
            {
                AudioEngine engine = new();
                if (!engine.Start())
                {
                    engine.Stop();
                    return null;
                }
                shared = engine;
            }
            references++;
            return shared;
        }
    }

    public void Release()
    {
        lock (Sync)
        {
            if (shared != this || references == 0)
            {
                return;
            }
            if (--references == 0)
            {
                Stop();
                shared = null;
            }
        }
    }

    public Voice? CreateVoice(int channels, int samplesPerSecond, int bitsPerSample)
    {
        if (channels is < 1 or > 2)
        {
            return null;
        }
        WaveFormatEx format = WaveFormatEx.ForPcm(channels, samplesPerSecond, bitsPerSample);
        XAudio2Voice[] sends = reverb != null ? [Master, reverb] : [Master];

        const float maxFrequencyRatio = 4.0f;
        if (!HResult.Check(xaudio2!.CreateSourceVoice(format, 0, maxFrequencyRatio, sends, out SourceVoice? voice),
                $"CreateSourceVoice({channels} channels, {samplesPerSecond} Hz, {bitsPerSample} bits)"))
        {
            return null;
        }
        if (reverb != null)
        {
            voice!.SetOutputMatrix(reverb, (uint)channels, 1, [0.0f, 0.0f]);
        }
        return new Voice(this, voice!, channels);
    }

    public bool SetReverb(uint environment, float volume, float decayTime, float damping)
    {
        if (reverb == null)
        {
            return false;
        }
        reverb.SetEffectParameters(0, Reverb.Parameters(environment, decayTime, damping));
        reverb.SetVolume(Math.Clamp(volume, 0.0f, 1.0f));
        return true;
    }

    private bool Start()
    {
        int created = XAudio2Library.Create(0, XAudio2Library.DefaultProcessor, out xaudio2);
        if (!HResult.Check(created, "XAudio2Create") || xaudio2 == null)
        {
            return false;
        }

        int deviceChannels = AudioEndpoint.MixChannels(out uint deviceMask);
        if (!HResult.Check(xaudio2.CreateMasteringVoice((uint)deviceChannels, XAudio2Library.DefaultSampleRate, 0,
                XAudio2Library.GameEffectsCategory, out mastering), "CreateMasteringVoice") || mastering == null)
        {
            return false;
        }

        VoiceDetails details = mastering.GetVoiceDetails();
        OutputChannels = (int)details.InputChannels;

        uint mask = mastering.GetChannelMask();
        if (deviceMask != 0 && deviceChannels == OutputChannels)
        {
            mask = deviceMask;
        }
        ChannelMask = mask != 0 ? mask : OutputChannels == 1 ? X3DAudio.SpeakerFrontCenter : X3DAudio.SpeakerFrontLeft | X3DAudio.SpeakerFrontRight;

        if (!HResult.Check(X3DAudio.Initialize(ChannelMask, Positional.SpeedOfSound, x3dInstance), "X3DAudioInitialize"))
        {
            return false;
        }

        if (HResult.Check(XAudio2Library.CreateReverb(out Unknown? reverbEffect), "CreateAudioReverb"))
        {
            if (HResult.Check(xaudio2.CreateSubmixVoice(1, details.InputSampleRate, reverbEffect!, 1, out XAudio2Voice? submix), "CreateSubmixVoice(reverb)"))
            {
                reverb = submix;
            }
            reverbEffect!.Dispose();
            SetReverb(Reverb.GenericEnvironment, 0.0f, 1.0f, 1.0f);
        }

        return true;
    }

    private void Stop()
    {
        reverb?.DestroyVoice();
        reverb = null;
        mastering?.DestroyVoice();
        mastering = null;
        xaudio2?.Dispose();
        xaudio2 = null;
        OutputChannels = 0;
        ChannelMask = 0;
    }
}
