using System;
using System.Numerics;
using Liberty.Audio.Interop;

namespace Liberty.Audio;

internal sealed class Voice : IDisposable
{
    private readonly AudioEngine engine;
    private SourceVoice? voice;

    private readonly float[] matrix = new float[2 * XAudio2Library.MaxAudioChannels];

    internal Voice(AudioEngine engine, SourceVoice voice, int channels)
    {
        this.engine = engine;
        this.voice = voice;
        Channels = channels;
    }

    public int Channels { get; }

    public bool Submit<T>(T[] data, int bytes, bool endOfStream = false, uint playBegin = 0,
        uint loopBegin = 0, uint loopLength = 0, uint loopCount = 0) where T : unmanaged
    {
        if (voice == null || bytes < 0)
        {
            return false;
        }
        return voice.SubmitSourceBuffer(data, (uint)bytes, endOfStream ? XAudio2Library.EndOfStream : 0, playBegin, loopBegin, loopLength,
            Math.Min(loopCount, XAudio2Library.LoopInfinite)) >= 0;
    }

    public void Start()
    {
        voice?.Start();
    }

    public void Stop()
    {
        voice?.Stop();
    }

    public void Flush()
    {
        voice?.FlushSourceBuffers();
    }

    public int BuffersQueued
    {
        get
        {
            return voice == null ? 0 : (int)voice.GetState(XAudio2Library.VoiceNoSamplesPlayed).BuffersQueued;
        }
    }

    public (ulong SamplesPlayed, int BuffersQueued) State
    {
        get
        {
            if (voice == null)
            {
                return (0, 0);
            }
            VoiceState state = voice.GetState(0);
            return (state.SamplesPlayed, (int)state.BuffersQueued);
        }
    }

    public void SetVolume(int centibels)
    {
        voice?.SetVolume(Positional.CentibelsToAmplitude(centibels));
    }

    public void SetFrequencyRatio(float ratio)
    {
        voice?.SetFrequencyRatio(ratio);
    }

    public void SetPan(int panCentibels)
    {
        if (voice == null)
        {
            return;
        }
        panCentibels = Math.Clamp(panCentibels, -10000, 10000);
        float leftGain = panCentibels > 0 ? Positional.CentibelsToAmplitude(-panCentibels) : 1.0f;
        float rightGain = panCentibels < 0 ? Positional.CentibelsToAmplitude(panCentibels) : 1.0f;

        int sources = Channels;
        int destinations = engine.OutputChannels;
        Array.Clear(matrix, 0, sources * destinations);
        int rightDestination = destinations > 1 ? 1 : 0;
        matrix[0 * sources + 0] = leftGain;
        matrix[rightDestination * sources + (sources - 1)] = rightGain;
        SetMatrices(0.0f);
    }

    public void Apply3D(in SoundListener listener, in SoundEmitter emitter, float frequencyRatio, float reverbSend)
    {
        if (voice == null)
        {
            return;
        }

        X3DAudio.Listener x3dListener = new() { OrientFront = Vector3.UnitZ, OrientTop = Vector3.UnitY };
        if (!emitter.HeadRelative)
        {
            x3dListener.OrientFront = listener.Front;
            x3dListener.OrientTop = listener.Top;
            Positional.Orthonormalize(ref x3dListener.OrientFront, ref x3dListener.OrientTop);
            x3dListener.Position = listener.Position;
            x3dListener.Velocity = listener.Velocity;
        }

        X3DAudio.EmitterSettings x3dEmitter = new()
        {
            ChannelCount = (uint)Channels,
            OrientFront = Vector3.UnitZ,
            OrientTop = Vector3.UnitY,
            Position = emitter.Position,
            Velocity = emitter.Velocity,
            CurveDistanceScaler = emitter.MaxDistance > 0.0f ? emitter.MaxDistance : 1.0f,
            DopplerScaler = Math.Clamp(listener.DopplerFactor, 0.0f, 10.0f),
        };

        int sources = Channels;
        int destinations = engine.OutputChannels;
        uint flags = X3DAudio.CalculateMatrix | X3DAudio.CalculateDoppler;
        if (engine.ReverbReturn != null)
        {
            flags |= X3DAudio.CalculateReverb;
        }
        X3DAudio.Calculate(engine.X3DInstance, x3dListener, x3dEmitter, flags, matrix, (uint)destinations, out float dopplerFactor,
            out float reverbLevel);

        Vector3 offset = x3dEmitter.Position - x3dListener.Position;
        float distance = MathF.Sqrt(Vector3.Dot(offset, offset));
        Vector3 right = Vector3.Cross(x3dListener.OrientTop, x3dListener.OrientFront);
        float side = distance > 0.0f ? Math.Clamp(Vector3.Dot(offset, right) / distance, -1.0f, 1.0f) : 0.0f;

        float level = Positional.ThreeDLevel * Positional.DistanceGain(distance, emitter, Math.Clamp(listener.RolloffFactor, 0.0f, 10.0f)) *
            Positional.ConeGain(offset, distance, emitter);

        if (destinations == 2)
        {
            (float leftGain, float rightGain) = Positional.StereoGains(side);
            for (int source = 0; source < sources; source++)
            {
                matrix[0 * sources + source] = level * leftGain / sources;
                matrix[1 * sources + source] = level * rightGain / sources;
            }
        }
        else
        {
            for (int source = 0; source < sources; source++)
            {
                float power = 0.0f;
                for (int destination = 0; destination < destinations; destination++)
                {
                    float coefficient = matrix[destination * sources + source];
                    power += coefficient * coefficient;
                }
                float scale = power > 0.0f ? level / (MathF.Sqrt(power) * sources) : 0.0f;
                for (int destination = 0; destination < destinations; destination++)
                {
                    matrix[destination * sources + source] *= scale;
                }
            }
        }

        voice.SetFrequencyRatio(frequencyRatio * dopplerFactor);
        SetMatrices(reverbSend < 0.0f ? reverbLevel : reverbSend);
    }

    public void Dispose()
    {
        if (voice == null)
        {
            return;
        }
        voice.Stop();
        voice.FlushSourceBuffers();
        voice.DestroyVoice();
        voice = null;
    }

    private void SetMatrices(float reverbSend)
    {
        int sources = Channels;
        voice!.SetOutputMatrix(engine.Master, (uint)sources, (uint)engine.OutputChannels, matrix);
        if (engine.ReverbReturn != null)
        {
            float level = Math.Clamp(reverbSend, 0.0f, 1.0f);
            voice.SetOutputMatrix(engine.ReverbReturn, (uint)sources, 1, [level, level]);
        }
    }
}
