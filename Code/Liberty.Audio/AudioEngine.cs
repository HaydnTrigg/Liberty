using System;
using System.Threading;
using Liberty.Audio.Interop;
using Liberty.Platform.Interop;

namespace Liberty.Audio;

internal sealed class AudioEngine
{
    private static readonly Lock s_sync = new();
    private static AudioEngine? s_shared;
    private static int s_references;

    private XAudio2? _xaudio2;
    private MasteringVoice? _mastering;
    private XAudio2Voice? _reverb;
    private readonly byte[] _x3dInstance = new byte[X3DAudio.HandleSize];

    private AudioEngine()
    {
    }

    public int OutputChannels { get; private set; }

    public uint ChannelMask { get; private set; }

    internal XAudio2Voice Master => _mastering!;

    internal XAudio2Voice? ReverbReturn => _reverb;

    internal ReadOnlySpan<byte> X3DInstance => _x3dInstance;

    public static AudioEngine? Acquire()
    {
        lock (s_sync)
        {
            if (s_shared == null)
            {
                AudioEngine engine = new();
                if (!engine.Start())
                {
                    engine.Stop();
                    return null;
                }
                s_shared = engine;
            }
            s_references++;
            return s_shared;
        }
    }

    public void Release()
    {
        lock (s_sync)
        {
            if (s_shared != this || s_references == 0)
            {
                return;
            }
            if (--s_references == 0)
            {
                Stop();
                s_shared = null;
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
        XAudio2Voice[] sends = _reverb != null ? [Master, _reverb] : [Master];
        const float MaxFrequencyRatio = 4.0f;
        if (!HResult.Check(_xaudio2!.CreateSourceVoice(format, 0, MaxFrequencyRatio, sends, out SourceVoice? voice),
                $"CreateSourceVoice({channels} channels, {samplesPerSecond} Hz, {bitsPerSample} bits)"))
        {
            return null;
        }
        if (_reverb != null)
        {
            voice!.SetOutputMatrix(_reverb, (uint)channels, 1, [0.0f, 0.0f]);
        }
        return new Voice(this, voice!, channels);
    }

    public bool SetReverb(uint environment, float volume, float decayTime, float damping)
    {
        if (_reverb == null)
        {
            return false;
        }
        _reverb.SetEffectParameters(0, Reverb.Parameters(environment, decayTime, damping));
        _reverb.SetVolume(Math.Clamp(volume, 0.0f, 1.0f));
        return true;
    }

    private bool Start()
    {
        int created = XAudio2Library.Create(0, XAudio2Library.DefaultProcessor, out _xaudio2);
        if (!HResult.Check(created, "XAudio2Create") || _xaudio2 == null)
        {
            return false;
        }

        int deviceChannels = AudioEndpoint.MixChannels(out uint deviceMask);
        if (!HResult.Check(_xaudio2.CreateMasteringVoice((uint)deviceChannels, XAudio2Library.DefaultSampleRate, 0,
                XAudio2Library.GameEffectsCategory, out _mastering), "CreateMasteringVoice") || _mastering == null)
        {
            return false;
        }

        VoiceDetails details = _mastering.GetVoiceDetails();
        OutputChannels = (int)details.InputChannels;

        uint mask = _mastering.GetChannelMask();
        if (deviceMask != 0 && deviceChannels == OutputChannels)
        {
            mask = deviceMask;
        }
        ChannelMask = mask != 0 ? mask : OutputChannels == 1 ? X3DAudio.SpeakerFrontCenter : X3DAudio.SpeakerFrontLeft | X3DAudio.SpeakerFrontRight;

        if (!HResult.Check(X3DAudio.Initialize(ChannelMask, Positional.SpeedOfSound, _x3dInstance), "X3DAudioInitialize"))
        {
            return false;
        }

        if (HResult.Check(XAudio2Library.CreateReverb(out Unknown? reverbEffect), "CreateAudioReverb"))
        {
            if (HResult.Check(_xaudio2.CreateSubmixVoice(1, details.InputSampleRate, reverbEffect!, 1, out XAudio2Voice? submix), "CreateSubmixVoice(reverb)"))
            {
                _reverb = submix;
            }
            reverbEffect!.Dispose();
            SetReverb(Reverb.GenericEnvironment, 0.0f, 1.0f, 1.0f);
        }

        return true;
    }

    private void Stop()
    {
        _reverb?.DestroyVoice();
        _reverb = null;
        _mastering?.DestroyVoice();
        _mastering = null;
        _xaudio2?.Dispose();
        _xaudio2 = null;
        OutputChannels = 0;
        ChannelMask = 0;
    }
}
