using System;
using Liberty.Audio.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Audio;

public sealed class AudioEngine
{
    private readonly XAudio2 _xaudio2;
    private readonly MasteringVoice _mastering;
    private XAudio2Voice? _reverb;
    private readonly byte[] _x3dInstance = new byte[X3DAudio.HandleSize];

    private AudioEngine(XAudio2 xaudio2, MasteringVoice mastering)
    {
        _xaudio2 = xaudio2;
        _mastering = mastering;
    }

    internal static AudioEngine? Current { get; private set; }

    internal int OutputChannels { get; private set; }

    internal uint ChannelMask { get; private set; }

    internal XAudio2Voice Master => _mastering;

    internal XAudio2Voice? ReverbReturn => _reverb;

    internal ReadOnlySpan<byte> X3DInstance => _x3dInstance;

    public static bool Start(bool muted)
    {
        Current ??= Create(muted);
        AudioStatistics.EngineRunning = Current != null;
        return Current != null;
    }

    public static void Stop()
    {
        Current?.Destroy();
        Current = null;
        AudioStatistics.EngineRunning = false;
    }

    internal Voice? CreateVoice(int channels, int samplesPerSecond, int bitsPerSample)
    {
        if (channels is < 1 or > SourcePcm.MaxChannels)
        {
            return null;
        }
        WaveFormatEx format = WaveFormatEx.ForPcm(channels, samplesPerSecond, bitsPerSample);
        XAudio2Voice[] sends = _reverb != null ? [Master, _reverb] : [Master];
        SourceVoice? voice = _xaudio2.CreateSourceVoice(format, XAudio2Library.MaxFrequencyRatio, sends);
        if (voice == null)
        {
            return null;
        }
        if (_reverb != null)
        {
            voice.SetOutputMatrix(_reverb, (uint)channels, 1, [0.0f, 0.0f]);
        }
        return new Voice(this, voice, channels);
    }

    internal bool SetReverb(in ReverbSettings settings)
    {
        if (_reverb == null)
        {
            return false;
        }
        _reverb.SetEffectParameters(0, Reverb.Parameters(settings.Environment, settings.Decay, settings.Damping));
        _reverb.SetVolume(Math.Clamp(settings.Volume, 0.0f, 1.0f));
        return true;
    }

    private static AudioEngine? Create(bool muted)
    {
        XAudio2? xaudio2 = XAudio2Library.Create();
        if (xaudio2 == null)
        {
            return null;
        }

        int deviceChannels = AudioEndpoint.MixChannels(out uint deviceMask);
        MasteringVoice? mastering = xaudio2.CreateMasteringVoice((uint)deviceChannels, XAudio2Library.DefaultSampleRate, XAudio2Library.GameEffectsCategory);
        if (mastering == null)
        {
            xaudio2.Dispose();
            return null;
        }

        AudioEngine engine = new(xaudio2, mastering);
        if (!engine.Initialize(deviceChannels, deviceMask))
        {
            engine.Destroy();
            return null;
        }
        if (muted)
        {
            mastering.SetVolume(0.0f);
        }
        return engine;
    }

    private bool Initialize(int deviceChannels, uint deviceMask)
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

        if (XAudio2Library.CreateReverb() is Unknown reverbEffect)
        {
            _reverb = _xaudio2.CreateSubmixVoice(1, details.InputSampleRate, reverbEffect, 1);
            reverbEffect.Dispose();
            SetReverb(ReverbSettings.EngineDefault);
        }
        return true;
    }

    private void Destroy()
    {
        _reverb?.DestroyVoice();
        _reverb = null;
        _mastering.DestroyVoice();
        _xaudio2.Dispose();
        OutputChannels = 0;
        ChannelMask = 0;
    }
}
