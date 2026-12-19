using System;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Platform;

namespace Liberty.Audio;

public sealed class SoundManager
{
    private const float MinDistanceLimit = 1.0f;
    private const float MaxDistanceLimit = 1000000000.0f;
    private const float MaxListenerDecayTime = 100.0f;
    private const uint MaxFrequency = 200000;

    private const uint DefaultMaxChannels = 64;

    private const float SecondsPerMillisecond = 0.001f;

    private readonly HashSet<SoundArchetype> _archetypes = [];
    private readonly List<SoundInstance> _playList = [];
    private readonly List<AudioSource> _started = [];
    private readonly List<AudioSource> _released = [];
    private readonly List<SoundInstance> _newInstances = [];
    private SoundSourceState[] _states = new SoundSourceState[32];
    private AudioEngine? _engine;
    private uint _currentTime;

    private bool _eaxRequested;
    private bool _eaxEnabled;
    private uint _maxChannels;
    private bool _threeDByDefault = true;
    private bool _neverSetStartPosition;
    private bool _extraDebugInfo;
    private float _maxPan = Positional.MaxPanDecibels;
    private int _handedness = 1;

    private ReverbSettings _reverb;

    private Vector3 _earFront = Vector3.UnitZ;
    private Vector3 _earTop = Vector3.UnitY;
    private Vector3 _earPosition;
    private Vector3 _earVelocity;

    public float DopplerFactor { get; set; } = 1;

    public float RolloffFactor { get; set; } = 1;

    public int PlayingCount => _playList.Count;

    public bool Startup(SoundManagerOptions options)
    {
        if (_engine != null)
        {
            return false;
        }
        _eaxRequested = options.UseEax;
        if (options.RightHanded)
        {
            _handedness = -1;
        }
        _reverb = options.Reverb;
        _threeDByDefault = options.ThreeDByDefault;
        _maxChannels = options.MaxChannels;
        _neverSetStartPosition = options.NeverSetStartPosition;
        _extraDebugInfo = options.ExtraDebugInfo;
        _maxPan = options.MaxPan;

        _engine = AudioEngine.Current;
        if (_engine == null)
        {
            Log.Warning("SoundManager: there is no audio engine.");
            return false;
        }

        if (_maxChannels == 0)
        {
            _maxChannels = DefaultMaxChannels;
        }
        SetMasterReverb(_reverb);
        ReportOptions(options);
        return true;
    }

    public void Shutdown()
    {
        StopAll();
        foreach (SoundArchetype archetype in _archetypes)
        {
            archetype.Destroyed = true;
        }
        _archetypes.Clear();
        if (_eaxEnabled)
        {
            SetMasterReverb(ReverbSettings.EngineDefault);
        }
        _engine = null;
        Notify();
    }

    public SoundArchetype? CreateArchetype(byte[] file, ArchetypeOptions options, string name)
    {
        SoundArchetype? archetype = _engine != null ? SoundArchetype.Create(file, options, _threeDByDefault, name) : null;
        if (archetype == null)
        {
            Log.Warning($"SoundMgr:Couldn't create archetype <{name}>.");
            AudioStatistics.ArchetypeFailures++;
            return null;
        }
        _archetypes.Add(archetype);
        AudioStatistics.Archetypes++;
        return archetype;
    }

    public void DestroyArchetype(SoundArchetype archetype)
    {
        if (!_archetypes.Remove(archetype))
        {
            return;
        }
        archetype.Destroyed = true;
        for (int instanceIndex = _playList.Count - 1; instanceIndex >= 0; instanceIndex--)
        {
            if (_playList[instanceIndex].Archetype == archetype)
            {
                Drop(_playList[instanceIndex]);
            }
        }
    }

    public void SetEarOrientation(Vector3 front, Vector3 top)
    {
        _earFront = Mirror(-front);
        _earTop = Mirror(top);
    }

    public void SetEarPosition(Vector3 position) => _earPosition = Mirror(position);

    public void SetEarVelocity(Vector3 velocity) => _earVelocity = Mirror(velocity);

    public (Vector3 Front, Vector3 Top, Vector3 Position, Vector3 Velocity) Ear =>
        (-Mirror(_earFront), Mirror(_earTop), Mirror(_earPosition), Mirror(_earVelocity));

    public bool SetMasterReverb(in ReverbSettings settings)
    {
        if (_engine == null)
        {
            return false;
        }
        _reverb = new(Enum.IsDefined(settings.Environment) ? settings.Environment : EaxEnvironment.Generic, Math.Clamp(settings.Volume, 0.0f, 1.0f),
            Math.Clamp(settings.Decay, Reverb.MinDecayTime, MaxListenerDecayTime), Math.Clamp(settings.Damping, 0.0f, Reverb.MaxDamping));
        if (_eaxRequested && _engine.SetReverb(_reverb))
        {
            _eaxEnabled = true;
            return true;
        }
        return false;
    }

    public ReverbSettings MasterReverb => _reverb;

    public void RemoveSound(AudioSource source)
    {
        if (source.Instance is SoundInstance instance)
        {
            Drop(instance);
        }
    }

    public void StopAll()
    {
        for (int index = _playList.Count - 1; index >= 0; index--)
        {
            Drop(_playList[index]);
        }
    }

    public static void PauseSound(AudioSource source) => source.Instance?.Voice.Stop();

    public static void ResumeSound(AudioSource source) => source.Instance?.Voice.Start();

    public void Update(IReadOnlyList<AudioSource> audioSources, uint now)
    {
        _currentTime = now;
        if (_states.Length < audioSources.Count)
        {
            _states = new SoundSourceState[Math.Max(audioSources.Count, _states.Length * 2)];
        }
        Span<SoundSourceState> sources = _states.AsSpan(0, audioSources.Count);
        for (int index = 0; index < sources.Length; index++)
        {
            sources[index] = new SoundSourceState { Source = audioSources[index] };
            audioSources[index].Describe(ref sources[index]);
        }

        foreach (SoundInstance instance in _playList)
        {
            instance.SourceIndex = -1;
        }
        for (int listIndex = 0; listIndex < sources.Length; listIndex++)
        {
            if (sources[listIndex].Archetype is { Destroyed: true })
            {
                sources[listIndex].Archetype = null;
            }
            if (sources[listIndex].Source.Instance is SoundInstance instance && instance.SourceIndex < 0)
            {
                instance.SourceIndex = listIndex;
            }
        }
        for (int index = _playList.Count - 1; index >= 0; index--)
        {
            if (_playList[index].SourceIndex < 0)
            {
                Drop(_playList[index]);
            }
        }

        List<SoundInstance> newInstances = _newInstances;
        newInstances.Clear();
        uint playing = 0;
        for (int listIndex = 0; listIndex < sources.Length; listIndex++)
        {
            ref readonly SoundSourceState sound = ref sources[listIndex];
            SoundInstance? existing = sound.Source.Instance;
            if (playing < _maxChannels && sound.IsOn && NeedToPlay(sound))
            {
                if (existing != null)
                {
                    Locate(existing, sound);
                    if (InRange(existing, sound))
                    {
                        playing++;
                    }
                    else
                    {
                        Drop(existing);
                    }
                }
                else if (IsAudible(sound))
                {
                    SoundInstance? instance = CreateInstance(sound);
                    if (instance != null)
                    {
                        instance.SourceIndex = listIndex;
                        playing++;
                        newInstances.Add(instance);
                        sound.Source.Instance = instance;
                        _started.Add(sound.Source);
                    }
                }
            }
            else if (existing != null)
            {
                Drop(existing);
                if (_extraDebugInfo)
                {
                    Log.Notice(playing < _maxChannels
                        ? $"Had to stop instance of arch {sound.Archetype?.Name} because it is no longer playing."
                        : $"Had to stop instance of arch {sound.Archetype?.Name} because max channels was exceeded.");
                }
            }
            else if (_extraDebugInfo)
            {
                Log.Notice(playing < _maxChannels
                    ? $"Ignoring instance of arch {sound.Archetype?.Name} because it is no longer playing."
                    : $"Ignoring instance of arch {sound.Archetype?.Name} because max channels was exceeded.");
            }
        }
        _playList.AddRange(newInstances);

        SoundListener listener = new()
        {
            Front = _earFront,
            Top = _earTop,
            Position = _earPosition,
            Velocity = _earVelocity,
            DopplerFactor = DopplerFactor,
            RolloffFactor = RolloffFactor,
        };
        newInstances.Clear();
        foreach (SoundInstance instance in _playList)
        {
            ApplyParameters(instance, sources[instance.SourceIndex], listener);
        }

        foreach (SoundInstance instance in _playList)
        {
            ref readonly SoundSourceState sound = ref sources[instance.SourceIndex];
            bool looping = sound.IsLooping;
            if (!UpdatePosition(instance, sound, out uint beginSample))
            {
                continue;
            }
            if (Play(instance, beginSample, looping))
            {
                instance.Playing = true;
            }
            else
            {
                Log.Warning($"SoundMgr:Couldn't start an instance of archetype {sound.Archetype?.Name}.");
                AudioStatistics.VoiceFailures++;
            }
        }
        Notify();
    }

    private void Notify()
    {
        int released = _released.Count;
        for (int index = 0; index < released; index++)
        {
            _released[index].InstanceReleased();
        }
        _released.RemoveRange(0, released);
        foreach (AudioSource source in _started)
        {
            source.InstanceStarted();
        }
        _started.Clear();
    }

    private Vector3 Mirror(Vector3 vector) => vector with { Z = vector.Z * _handedness };

    private void Drop(SoundInstance instance)
    {
        _playList.Remove(instance);
        instance.Source.Instance = null;
        instance.Dispose();
        _released.Add(instance.Source);
    }

    private bool Finished(in SoundSourceState sound)
    {
        if (sound.IsLooping)
        {
            return false;
        }
        if (sound.Archetype is not SoundArchetype archetype)
        {
            return true;
        }
        return _currentTime > unchecked(archetype.Duration(archetype.HasFrequencyControl ? sound.Pitch : 0) + sound.StartTime);
    }

    private bool NeedToPlay(in SoundSourceState sound) => !Finished(sound) && _currentTime >= sound.StartTime;

    private void Locate(SoundInstance instance, in SoundSourceState sound)
    {
        if (sound.Is3D)
        {
            instance.Emitter.Position = Mirror(sound.Position);
            instance.Emitter.MaxDistance = sound.MaxDistance;
            instance.Emitter.MinDistance = sound.MinDistance;
        }
    }

    private bool InRange(SoundInstance instance, in SoundSourceState sound) =>
        !sound.Is3D || !instance.Archetype.MutesAtMaxDistance ||
        (instance.Emitter.Position - _earPosition).LengthSquared() < instance.Emitter.MaxDistance * instance.Emitter.MaxDistance;

    private bool IsAudible(in SoundSourceState sound)
    {
        if (!sound.Is3D)
        {
            return true;
        }
        if (sound.Archetype is not SoundArchetype archetype)
        {
            return false;
        }
        if (!archetype.Options.MutesAtMaxDistance)
        {
            return true;
        }
        return (Mirror(sound.Position) - _earPosition).LengthSquared() < sound.MaxDistance * sound.MaxDistance;
    }

    private SoundInstance? CreateInstance(in SoundSourceState sound)
    {
        if (sound.Archetype is SoundArchetype archetype && _engine != null)
        {
            Voice? voice = _engine.CreateVoice(archetype.Channels, archetype.SamplesPerSecond, archetype.BitsPerSample);
            if (voice != null)
            {
                SoundInstance instance = new(sound.Source, archetype, voice);
                Locate(instance, sound);
                return instance;
            }
            Log.Warning($"SoundMgr:Couldn't create a voice for archetype {sound.Archetype?.Name}.");
            AudioStatistics.VoiceFailures++;
        }
        if (sound.Archetype != null)
        {
            Log.Warning($"SoundMgr:Couldn't create an instance of archetype {sound.Archetype?.Name}.");
        }
        return null;
    }

    private void ApplyParameters(SoundInstance instance, in SoundSourceState sound, in SoundListener listener)
    {
        float attenuation = sound.Attenuation;
        bool positioned = false;

        if (sound.Is3D)
        {
            if (instance.Archetype.Is3D)
            {
                positioned = true;
                ref SoundEmitter emitter = ref instance.Emitter;
                SoundCone cone = sound.Cone;
                emitter.ConeInsideAngle = Math.Min(cone.Inside, SoundCone.FullAngle);
                emitter.ConeOutsideAngle = Math.Min(cone.Outside, SoundCone.FullAngle);
                emitter.ConeOrientation = Mirror(cone.Orientation);
                emitter.ConeOutsideVolume = cone.OutsideAttenuation;
                emitter.Velocity = Mirror(sound.Velocity);
                emitter.MinDistance = Math.Clamp(emitter.MinDistance, MinDistanceLimit, MaxDistanceLimit);
                emitter.MaxDistance = Math.Clamp(emitter.MaxDistance, MinDistanceLimit, MaxDistanceLimit);
            }
            else
            {
                Vector3 offset = instance.Emitter.Position - _earPosition;
                float distanceSquared = offset.LengthSquared();
                float distance = MathF.Sqrt(distanceSquared);
                float minDistance = instance.Emitter.MinDistance;
                if (distanceSquared > minDistance * minDistance)
                {
                    attenuation += (float)(10.0 * Math.Log10(minDistance / ((distance - minDistance) * RolloffFactor + minDistance)));
                }
                if (instance.Archetype.IsPan && distance > 0.0f)
                {
                    Vector3 right = Vector3.Cross(_earTop, _earFront);
                    instance.Pan = Vector3.Dot(offset / distance, right) * _maxPan;
                }
            }
        }
        else if (instance.Archetype.IsPan)
        {
            instance.Pan = sound.Pan;
        }

        if (sound.Archetype is SoundArchetype archetype)
        {
            if (instance.Archetype.HasFrequencyControl)
            {
                uint frequency = (uint)(SoundArchetype.PitchFactor(sound.Pitch) * archetype.SamplesPerSecond);
                frequency = Math.Clamp(frequency, SoundArchetype.MinFrequency, MaxFrequency);
                instance.FrequencyRatio = (float)frequency / instance.Archetype.SamplesPerSecond;
            }
            instance.Voice.SetVolume(archetype.BaseAttenuation + attenuation);
        }

        if (positioned)
        {
            instance.Voice.Apply3D(listener, instance.Emitter, instance.FrequencyRatio, _eaxEnabled);
        }
        else
        {
            instance.Voice.SetFrequencyRatio(instance.FrequencyRatio);
            instance.Voice.SetPan(instance.Archetype.IsPan ? instance.Pan : 0);
        }
    }

    private bool UpdatePosition(SoundInstance instance, in SoundSourceState sound, out uint beginSample)
    {
        beginSample = 0;
        bool playing = instance.Playing;
        if (playing && instance.StartTime == sound.StartTime)
        {
            return false;
        }
        instance.StartTime = sound.StartTime;

        if (_neverSetStartPosition)
        {
            return !playing;
        }
        if (sound.Archetype is not SoundArchetype archetype)
        {
            return false;
        }

        uint milliseconds = unchecked(_currentTime - sound.StartTime);
        if (instance.Archetype.HasFrequencyControl)
        {
            milliseconds = (uint)(milliseconds * SoundArchetype.PitchFactor(sound.Pitch));
        }

        uint offset = (uint)(milliseconds * (double)SecondsPerMillisecond * archetype.SamplesPerSecond);
        if (sound.IsLooping)
        {
            offset %= (uint)archetype.SampleCount;
        }

        bool starts = offset < archetype.SampleCount && offset < instance.Archetype.SampleCount;
        if (starts && _extraDebugInfo && !sound.IsLooping)
        {
            Log.Notice($"Setting start offset {offset * archetype.FrameBytes} for non-looping instance of {sound.Archetype?.Name}.");
        }
        beginSample = offset;
        return starts;
    }

    private static bool Play(SoundInstance instance, uint beginSample, bool looping)
    {
        SoundArchetype archetype = instance.Archetype;
        Voice voice = instance.Voice;
        voice.Stop();
        voice.Flush();
        bool submitted;
        if (looping)
        {
            submitted = voice.Submit(archetype.Samples, archetype.Samples.Length, playBegin: beginSample,
                loopLength: (uint)archetype.SampleCount, loopCount: Interop.XAudio2Library.LoopInfinite);
        }
        else
        {
            submitted = voice.Submit(archetype.Samples, archetype.Samples.Length, endOfStream: true, playBegin: beginSample);
        }
        if (!submitted)
        {
            return false;
        }
        voice.Start();
        return true;
    }

    private void ReportOptions(SoundManagerOptions options)
    {
        if (options.RightHanded)
        {
            Log.Notice("SoundMgr:Using Right Handed Coordinates.");
        }
        if (_neverSetStartPosition)
        {
            Log.Notice("SoundMgr:Offsetting start times disabled.");
        }
        if (_extraDebugInfo)
        {
            Log.Notice("SoundMgr:Extra debug info enabled.");
        }
        Log.Notice($"SoundMgr:EAX {(_eaxEnabled ? "ENABLED" : "DISABLED")}.");
        Log.Notice($"SoundMgr:Max channels set to {_maxChannels}.");
    }
}
