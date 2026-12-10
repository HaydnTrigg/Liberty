using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Audio.Interop;

namespace Liberty.Audio;

internal sealed unsafe class Voice : IDisposable
{
    private readonly AudioEngine engine;
    private SourceVoice* voice;

    private readonly float[] matrix = GC.AllocateArray<float>(2 * XAudio2Library.MaxAudioChannels, pinned: true);

    private static readonly X3DAudio.DistanceCurvePoint* FlatCurvePoints = MakeFlatCurvePoints();
    private static readonly X3DAudio.DistanceCurve* FlatCurve = MakeFlatCurve();

    private static readonly float* ChannelAzimuths = (float*)NativeMemory.AllocZeroed(2 * sizeof(float));

    internal Voice(AudioEngine engine, SourceVoice* voice, int channels)
    {
        this.engine = engine;
        this.voice = voice;
        Channels = channels;
    }

    public int Channels { get; }

    public ReadOnlySpan<float> OutputMatrix => matrix.AsSpan(0, Channels * engine.OutputChannels);

    public bool Submit<T>(T[] data, int offset, int bytes, bool endOfStream = false, uint playBegin = 0,
        uint loopBegin = 0, uint loopLength = 0, uint loopCount = 0) where T : unmanaged
    {
        if (voice == null || offset < 0 || bytes < 0 || (long)offset + bytes > (long)data.Length * sizeof(T))
        {
            return false;
        }
        XAudio2Buffer buffer = new()
        {
            Flags = endOfStream ? XAudio2Library.EndOfStream : 0,
            AudioBytes = (uint)bytes,
            AudioData = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(data)) + offset,
            PlayBegin = playBegin,
            LoopBegin = loopBegin,
            LoopLength = loopLength,
            LoopCount = Math.Min(loopCount, XAudio2Library.LoopInfinite),
        };
        return voice->SubmitSourceBuffer(&buffer) >= 0;
    }

    public void Start()
    {
        if (voice != null)
        {
            voice->Start();
        }
    }

    public void Stop()
    {
        if (voice != null)
        {
            voice->Stop();
        }
    }

    public void Flush()
    {
        if (voice != null)
        {
            voice->FlushSourceBuffers();
        }
    }

    public int BuffersQueued
    {
        get
        {
            if (voice == null)
            {
                return 0;
            }
            VoiceState state;
            voice->GetState(&state, XAudio2Library.VoiceNoSamplesPlayed);
            return (int)state.BuffersQueued;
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
            VoiceState state;
            voice->GetState(&state, 0);
            return (state.SamplesPlayed, (int)state.BuffersQueued);
        }
    }

    public void SetVolume(int centibels)
    {
        if (voice != null)
        {
            voice->Voice->SetVolume(Positional.CentibelsToAmplitude(centibels));
        }
    }

    public void SetFrequencyRatio(float ratio)
    {
        if (voice != null)
        {
            voice->SetFrequencyRatio(ratio);
        }
    }

    public void SetPan(int panCentibels, float reverbSend)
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
        SetMatrices(reverbSend);
    }

    public void Apply3D(in SoundListener listener, in SoundEmitter emitter, float frequencyRatio, float reverbSend)
    {
        if (voice == null)
        {
            return;
        }

        float metersPerUnit = listener.DistanceFactor > 0.0f ? listener.DistanceFactor : 1.0f;

        X3DAudio.Listener x3dListener = new() { OrientFront = Vector3.UnitZ, OrientTop = Vector3.UnitY };
        if (!emitter.HeadRelative)
        {
            x3dListener.OrientFront = listener.Front;
            x3dListener.OrientTop = listener.Top;
            Positional.Orthonormalize(ref x3dListener.OrientFront, ref x3dListener.OrientTop);
            x3dListener.Position = listener.Position;
            x3dListener.Velocity = listener.Velocity * metersPerUnit;
        }

        X3DAudio.Emitter x3dEmitter = new()
        {
            ChannelCount = (uint)Channels,
            ChannelAzimuths = Channels > 1 ? ChannelAzimuths : null,
            OrientFront = Vector3.UnitZ,
            OrientTop = Vector3.UnitY,
            Position = emitter.Position,
            Velocity = emitter.Velocity * metersPerUnit,
            VolumeCurve = FlatCurve,
            CurveDistanceScaler = emitter.MaxDistance > 0.0f ? emitter.MaxDistance : 1.0f,
            DopplerScaler = Math.Clamp(listener.DopplerFactor, 0.0f, 10.0f),
        };

        int sources = Channels;
        int destinations = engine.OutputChannels;
        X3DAudio.DspSettings dsp;
        fixed (float* coefficients = matrix)
        fixed (byte* instance = engine.X3DInstance)
        {
            dsp = new X3DAudio.DspSettings
            {
                MatrixCoefficients = coefficients,
                SourceChannelCount = (uint)sources,
                DestinationChannelCount = (uint)destinations,
            };
            uint flags = X3DAudio.CalculateMatrix | X3DAudio.CalculateDoppler;
            if (engine.ReverbReturn != null)
            {
                flags |= X3DAudio.CalculateReverb;
            }
            X3DAudio.X3DAudioCalculate(instance, &x3dListener, &x3dEmitter, flags, &dsp);
        }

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

        voice->SetFrequencyRatio(frequencyRatio * dsp.DopplerFactor);
        SetMatrices(reverbSend < 0.0f ? dsp.ReverbLevel : reverbSend);
    }

    public void Dispose()
    {
        if (voice == null)
        {
            return;
        }
        voice->Stop();
        voice->FlushSourceBuffers();
        voice->Voice->DestroyVoice();
        voice = null;
    }

    private void SetMatrices(float reverbSend)
    {
        int sources = Channels;
        fixed (float* coefficients = matrix)
        {
            voice->Voice->SetOutputMatrix(engine.Master, (uint)sources, (uint)engine.OutputChannels, coefficients);
        }
        if (engine.ReverbReturn != null)
        {
            float level = Math.Clamp(reverbSend, 0.0f, 1.0f);
            float* reverbMatrix = stackalloc float[2] { level, level };
            voice->Voice->SetOutputMatrix(engine.ReverbReturn, (uint)sources, 1, reverbMatrix);
        }
    }

    private static X3DAudio.DistanceCurvePoint* MakeFlatCurvePoints()
    {
        X3DAudio.DistanceCurvePoint* points = (X3DAudio.DistanceCurvePoint*)NativeMemory.Alloc(2, (nuint)sizeof(X3DAudio.DistanceCurvePoint));
        points[0] = new X3DAudio.DistanceCurvePoint { Distance = 0.0f, DspSetting = 1.0f };
        points[1] = new X3DAudio.DistanceCurvePoint { Distance = 1.0f, DspSetting = 1.0f };
        return points;
    }

    private static X3DAudio.DistanceCurve* MakeFlatCurve()
    {
        X3DAudio.DistanceCurve* curve = (X3DAudio.DistanceCurve*)NativeMemory.Alloc((nuint)sizeof(X3DAudio.DistanceCurve));
        *curve = new X3DAudio.DistanceCurve { Points = FlatCurvePoints, PointCount = 2 };
        return curve;
    }
}
