using System;
using System.Numerics;
using Liberty.Audio.Interop;

namespace Liberty.Audio;

internal sealed class Voice(AudioEngine engine, SourceVoice voice, int channels) : IDisposable
{
    private readonly AudioEngine _engine = engine;
    private readonly SourceVoice _voice = voice;
    private float _volume;

    private readonly float[] _matrix = new float[SourcePcm.MaxChannels * XAudio2Library.MaxAudioChannels];

    public int Channels { get; } = channels;

    public bool Submit<T>(T[] samples, int bytes, bool endOfStream = false, uint playBegin = 0,
        uint loopLength = 0, uint loopCount = 0) where T : unmanaged =>
        bytes >= 0 && _voice.SubmitSourceBuffer(samples, (uint)bytes, endOfStream ? XAudio2Library.EndOfStream : 0, playBegin, loopLength,
            Math.Min(loopCount, XAudio2Library.LoopInfinite)) >= 0;

    public void Start() => _voice.Start();

    public void Stop() => _voice.Stop();

    public void Flush() => _voice.FlushSourceBuffers();

    public int BuffersQueued => (int)_voice.GetState(XAudio2Library.VoiceNoSamplesPlayed).BuffersQueued;

    public ulong SamplesPlayed => _voice.GetState(0).SamplesPlayed;

    public void SetVolume(float decibels)
    {
        if (decibels == _volume)
        {
            return;
        }
        _volume = decibels;
        _voice.SetVolume(Positional.DecibelsToAmplitude(decibels));
    }

    public void SetFrequencyRatio(float ratio) =>
        _voice.SetFrequencyRatio(float.IsFinite(ratio) ? Math.Clamp(ratio, XAudio2Library.MinFrequencyRatio, XAudio2Library.MaxFrequencyRatio) : 1.0f);

    public void SetPan(float decibels)
    {
        int sources = Channels;
        int destinations = _engine.OutputChannels;
        decibels = destinations > 1 ? Math.Clamp(decibels, -Positional.MaxPanDecibels, Positional.MaxPanDecibels) : 0.0f;
        float leftGain = decibels > 0.0f ? Positional.DecibelsToAmplitude(-decibels) : 1.0f;
        float rightGain = decibels < 0.0f ? Positional.DecibelsToAmplitude(decibels) : 1.0f;

        Array.Clear(_matrix, 0, sources * destinations);
        int rightDestination = destinations > 1 ? 1 : 0;
        _matrix[0 * sources + 0] = leftGain;
        _matrix[rightDestination * sources + (sources - 1)] = rightGain;
        SetMatrices(0.0f);
    }

    public void Apply3D(in SoundListener listener, in SoundEmitter emitter, float frequencyRatio, bool reverb)
    {
        X3DAudio.Listener x3dListener = new() { OrientFront = listener.Front, OrientTop = listener.Top, Position = listener.Position, Velocity = listener.Velocity };
        Positional.Orthonormalize(ref x3dListener.OrientFront, ref x3dListener.OrientTop);

        X3DAudio.EmitterSettings x3dEmitter = new()
        {
            ChannelCount = (uint)Channels,
            OrientFront = Vector3.UnitZ,
            OrientTop = Vector3.UnitY,
            Position = emitter.Position,
            Velocity = emitter.Velocity,
            CurveDistanceScaler = emitter.MaxDistance > 0.0f ? emitter.MaxDistance : 1.0f,
            DopplerScaler = Math.Clamp(listener.DopplerFactor, 0.0f, Positional.MaxDopplerFactor),
        };

        int sources = Channels;
        int destinations = _engine.OutputChannels;
        uint flags = X3DAudio.CalculateMatrix | X3DAudio.CalculateDoppler;
        if (_engine.ReverbReturn != null)
        {
            flags |= X3DAudio.CalculateReverb;
        }
        X3DAudio.Calculate(_engine.X3DInstance, x3dListener, x3dEmitter, flags, _matrix, (uint)destinations, out float dopplerFactor,
            out float reverbLevel);

        Vector3 offset = x3dEmitter.Position - x3dListener.Position;
        float distance = MathF.Sqrt(Vector3.Dot(offset, offset));
        Vector3 right = Vector3.Cross(x3dListener.OrientTop, x3dListener.OrientFront);
        float sineTowardRight = distance > 0.0f ? Math.Clamp(Vector3.Dot(offset, right) / distance, -1.0f, 1.0f) : 0.0f;

        float level = Positional.ThreeDLevel * Positional.DistanceGain(distance, emitter, Math.Clamp(listener.RolloffFactor, 0.0f, Positional.MaxRolloffFactor)) *
            Positional.ConeGain(offset, distance, emitter);

        if (destinations == 2)
        {
            (float leftGain, float rightGain) = Positional.StereoGains(sineTowardRight);
            for (int source = 0; source < sources; source++)
            {
                _matrix[0 * sources + source] = level * leftGain / sources;
                _matrix[1 * sources + source] = level * rightGain / sources;
            }
        }
        else
        {
            for (int source = 0; source < sources; source++)
            {
                float power = 0.0f;
                for (int destination = 0; destination < destinations; destination++)
                {
                    float coefficient = _matrix[destination * sources + source];
                    power += coefficient * coefficient;
                }
                float scale = power > 0.0f ? level / (MathF.Sqrt(power) * sources) : 0.0f;
                for (int destination = 0; destination < destinations; destination++)
                {
                    _matrix[destination * sources + source] *= scale;
                }
            }
        }

        SetFrequencyRatio(frequencyRatio * dopplerFactor);
        SetMatrices(reverb ? reverbLevel : 0.0f);
    }

    public void Dispose()
    {
        _voice.Stop();
        _voice.FlushSourceBuffers();
        _voice.DestroyVoice();
    }

    private void SetMatrices(float reverbSend)
    {
        int sources = Channels;
        _voice.SetOutputMatrix(_engine.Master, (uint)sources, (uint)_engine.OutputChannels, _matrix);
        if (_engine.ReverbReturn != null)
        {
            float level = Math.Clamp(reverbSend, 0.0f, 1.0f);
            _voice.SetOutputMatrix(_engine.ReverbReturn, (uint)sources, 1, [level, level]);
        }
    }
}
