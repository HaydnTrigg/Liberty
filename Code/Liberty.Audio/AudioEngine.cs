using System;
using System.Threading;
using Liberty.Audio.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Audio;

internal sealed unsafe class AudioEngine
{
    private static readonly Lock Sync = new();
    private static AudioEngine? shared;
    private static int references;

    private XAudio2* xaudio2;
    private MasteringVoice* mastering;
    private XAudio2Voice* reverb;
    private readonly byte[] x3dInstance = new byte[X3DAudio.HandleSize];

    private AudioEngine()
    {
    }

    public int OutputChannels { get; private set; }

    public uint ChannelMask { get; private set; }

    internal XAudio2Voice* Master => mastering->Voice;

    internal XAudio2Voice* ReverbReturn => reverb;

    internal ReadOnlySpan<byte> X3DInstance => x3dInstance;

    public static bool IsRunning
    {
        get
        {
            lock (Sync)
            {
                return shared != null;
            }
        }
    }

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
        SendDescriptor* sends = stackalloc SendDescriptor[2];
        uint sendCount = 0;
        sends[sendCount++] = new SendDescriptor { OutputVoice = Master };
        if (reverb != null)
        {
            sends[sendCount++] = new SendDescriptor { OutputVoice = reverb };
        }
        VoiceSends sendList = new() { SendCount = sendCount, Sends = sends };

        SourceVoice* voice = null;
        const float maxFrequencyRatio = 4.0f;
        if (!HResult.Check(xaudio2->CreateSourceVoice(&voice, &format, 0, maxFrequencyRatio, null, &sendList, null),
                $"CreateSourceVoice({channels} channels, {samplesPerSecond} Hz, {bitsPerSample} bits)"))
        {
            return null;
        }
        if (reverb != null)
        {
            float* silent = stackalloc float[2];
            voice->Voice->SetOutputMatrix(reverb, (uint)channels, 1, silent);
        }
        return new Voice(this, voice, channels);
    }

    public bool SetReverb(uint environment, float volume, float decayTime, float damping)
    {
        if (reverb == null)
        {
            return false;
        }
        ReverbParameters parameters = Reverb.Parameters(environment, decayTime, damping);
        reverb->SetEffectParameters(0, &parameters, (uint)sizeof(ReverbParameters));
        reverb->SetVolume(Math.Clamp(volume, 0.0f, 1.0f));
        return true;
    }

    private bool Start()
    {
        XAudio2* engine = null;
        if (!HResult.Check(XAudio2Library.XAudio2Create(&engine, 0, XAudio2Library.DefaultProcessor), "XAudio2Create") || engine == null)
        {
            return false;
        }
        xaudio2 = engine;

        int deviceChannels = AudioEndpoint.MixChannels(out uint deviceMask);
        MasteringVoice* master = null;
        if (!HResult.Check(xaudio2->CreateMasteringVoice(&master, (uint)deviceChannels, XAudio2Library.DefaultSampleRate, 0, null, null,
                XAudio2Library.GameEffectsCategory), "CreateMasteringVoice") || master == null)
        {
            return false;
        }
        mastering = master;

        VoiceDetails details;
        Master->GetVoiceDetails(&details);
        OutputChannels = (int)details.InputChannels;

        uint mask = 0;
        mastering->GetChannelMask(&mask);
        if (deviceMask != 0 && deviceChannels == OutputChannels)
        {
            mask = deviceMask;
        }
        ChannelMask = mask != 0 ? mask : OutputChannels == 1 ? X3DAudio.SpeakerFrontCenter : X3DAudio.SpeakerFrontLeft | X3DAudio.SpeakerFrontRight;

        fixed (byte* instance = x3dInstance)
        {
            if (!HResult.Check(X3DAudio.X3DAudioInitialize(ChannelMask, Positional.SpeedOfSound, instance), "X3DAudioInitialize"))
            {
                return false;
            }
        }

        void* reverbEffect = null;
        if (HResult.Check(XAudio2Library.CreateAudioReverb(&reverbEffect), "CreateAudioReverb"))
        {
            EffectDescriptor descriptor = new() { Effect = reverbEffect, InitialState = 1, OutputChannels = 1 };
            EffectChain chain = new() { EffectCount = 1, EffectDescriptors = &descriptor };
            XAudio2Voice* submix = null;
            if (HResult.Check(xaudio2->CreateSubmixVoice(&submix, 1, details.InputSampleRate, 0, 0, null, &chain), "CreateSubmixVoice(reverb)"))
            {
                reverb = submix;
            }
            Com.Release(reverbEffect);
            SetReverb(Reverb.GenericEnvironment, 0.0f, 1.0f, 1.0f);
        }

        return true;
    }

    private void Stop()
    {
        if (reverb != null)
        {
            reverb->DestroyVoice();
            reverb = null;
        }
        if (mastering != null)
        {
            Master->DestroyVoice();
            mastering = null;
        }
        if (xaudio2 != null)
        {
            Com.Release(xaudio2);
            xaudio2 = null;
        }
        OutputChannels = 0;
        ChannelMask = 0;
    }
}
