using System;
using System.Threading;
using Liberty.Audio.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Audio;

internal sealed class AudioEngine
{
    private static readonly Lock s_sync = new();
    private static AudioEngine? s_shared;
    private static int s_references;

    private readonly XAudio2 _xaudio2;
    private readonly MasteringVoice _mastering;
    private XAudio2Voice? _reverb;
    private readonly byte[] _x3dInstance = new byte[X3DAudio.HandleSize];

    private AudioEngine(XAudio2 xaudio2, MasteringVoice mastering)
    {
        _xaudio2 = xaudio2;
        _mastering = mastering;
    }

    public int OutputChannels { get; private set; }

    public uint ChannelMask { get; private set; }

    internal XAudio2Voice Master => _mastering;

    internal XAudio2Voice? ReverbReturn => _reverb;

    internal ReadOnlySpan<byte> X3DInstance => _x3dInstance;

    public static AudioEngine? Acquire()
    {
        lock (s_sync)
        {
            s_shared ??= Create();
            if (s_shared == null)
            {
                return null;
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
        if (channels is < 1 or > SourcePcm.MaxChannels)
        {
            return null;
        }
        WaveFormatEx format = WaveFormatEx.ForPcm(channels, samplesPerSecond, bitsPerSample);
        XAudio2Voice[] sends = _reverb != null ? [Master, _reverb] : [Master];
        const float MaxFrequencyRatio = 4.0f;
        if (!HResult.Check(_xaudio2.CreateSourceVoice(format, 0, MaxFrequencyRatio, sends, out SourceVoice? voice),
                $"CreateSourceVoice({channels} channels, {samplesPerSecond} Hz, {bitsPerSample} bits)") || voice == null)
        {
            return null;
        }
        if (_reverb != null)
        {
            voice.SetOutputMatrix(_reverb, (uint)channels, 1, [0.0f, 0.0f]);
        }
        return new Voice(this, voice, channels);
    }

    public bool SetReverb(EaxEnvironment environment, float volume, float decayTime, float damping)
    {
        if (_reverb == null)
        {
            return false;
        }
        _reverb.SetEffectParameters(0, Reverb.Parameters(environment, decayTime, damping));
        _reverb.SetVolume(Math.Clamp(volume, 0.0f, 1.0f));
        return true;
    }

    private static AudioEngine? Create()
    {
        int created = XAudio2Library.Create(0, XAudio2Library.DefaultProcessor, out XAudio2? xaudio2);
        if (!HResult.Check(created, "XAudio2Create") || xaudio2 == null)
        {
            xaudio2?.Dispose();
            return null;
        }

        int deviceChannels = AudioEndpoint.MixChannels(out uint deviceMask);
        if (!HResult.Check(xaudio2.CreateMasteringVoice((uint)deviceChannels, XAudio2Library.DefaultSampleRate, 0,
                XAudio2Library.GameEffectsCategory, out MasteringVoice? mastering), "CreateMasteringVoice") || mastering == null)
        {
            xaudio2.Dispose();
            return null;
        }

        AudioEngine engine = new(xaudio2, mastering);
        if (!engine.Start(deviceChannels, deviceMask))
        {
            engine.Stop();
            return null;
        }
        return engine;
    }

    private bool Start(int deviceChannels, uint deviceMask)
    {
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

        if (HResult.Check(XAudio2Library.CreateReverb(out Unknown? reverbEffect), "CreateAudioReverb") && reverbEffect != null)
        {
            if (HResult.Check(_xaudio2.CreateSubmixVoice(1, details.InputSampleRate, reverbEffect, 1, out XAudio2Voice? submix), "CreateSubmixVoice(reverb)"))
            {
                _reverb = submix;
            }
            reverbEffect.Dispose();
            SetReverb(EaxEnvironment.Generic, 0.0f, 1.0f, 1.0f);
        }

        if (SoundManager.Muted)
        {
            Master.SetVolume(0.0f);
        }
        return true;
    }

    private void Stop()
    {
        _reverb?.DestroyVoice();
        _reverb = null;
        _mastering.DestroyVoice();
        _xaudio2.Dispose();
        OutputChannels = 0;
        ChannelMask = 0;
    }
}
