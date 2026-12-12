using System;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Audio.Decoding;
using Liberty.Platform;

namespace Liberty.Audio;

public sealed class SoundManager
{
    public const int InvalidArchetype = -1;

    private const int MinVolume = -10000;
    private const int MaxVolume = 0;
    private const int MinPan = -10000;
    private const int MaxPan = 10000;
    private const uint MinFrequency = 100;
    private const uint MaxFrequency = 200000;

    private const uint DefaultMaxChannels = 64;

    private const float SecondsPerMillisecond = 0.001f;

    private readonly Dictionary<int, SoundArchetype> _archetypes = [];
    private readonly List<SoundInstance> _playList = [];
    private readonly List<nuint> _releasedOutside = [];
    private int _nextArchetype = 1;
    private AudioEngine? _engine;
    private uint _currentTime;

    private DeviceOptions _requestedOptions;
    private DeviceOptions _deviceOptions;
    private uint _maxChannels;
    private bool _threeDByDefault = true;
    private bool _neverSetStartPosition;
    private bool _extraDebugInfo;
    private float _maxPan = 10000;
    private int _handedness = 1;

    private (uint Environment, float Volume, float Decay, float Damping) _reverb;

    private static readonly (uint Environment, float Volume, float Decay, float Damping) s_engineDefaultReverb = (Reverb.GenericEnvironment, 0.0f, 1.0f, 1.0f);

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
        _requestedOptions = options.RequestedOptions;
        const DeviceOptions Algorithms = DeviceOptions.Software3DFull | DeviceOptions.Software3DLight | DeviceOptions.Software3DBasic | DeviceOptions.Software3DUserDefined;
        _deviceOptions |= _requestedOptions & (Algorithms | DeviceOptions.RightHanded | DeviceOptions.CreateAll2DInSoftware);
        if ((_requestedOptions & DeviceOptions.RightHanded) != 0)
        {
            _handedness = -1;
        }
        _reverb = (options.ReverbEnvironment, options.ReverbVolume, options.ReverbDecay, options.ReverbDamping);
        _threeDByDefault = options.Algorithm != SoftwareAlgorithm.None;
        _maxChannels = options.MaxChannels;
        _neverSetStartPosition = options.NeverSetStartPosition;
        _extraDebugInfo = options.ExtraDebugInfo;
        _maxPan = options.MaxPan;

        _engine = AudioEngine.Acquire();
        if (_engine == null)
        {
            Log.Warning("SoundManager: failed to start the audio engine.");
            return false;
        }
        AudioStatistics.EngineStarted();

        _deviceOptions &= ~(DeviceOptions.Use2DHardware | DeviceOptions.Use3DHardware);
        if (_maxChannels == 0)
        {
            _maxChannels = DefaultMaxChannels;
        }
        SetMasterReverb(_reverb.Environment, _reverb.Volume, _reverb.Decay, _reverb.Damping);
        ReportOptions();
        return true;
    }

    public void Shutdown()
    {
        StopAll();
        _archetypes.Clear();
        if ((_deviceOptions & DeviceOptions.UseEax) != 0)
        {
            SetMasterReverb(s_engineDefaultReverb.Environment, s_engineDefaultReverb.Volume, s_engineDefaultReverb.Decay, s_engineDefaultReverb.Damping);
        }
        if (_engine != null)
        {
            _engine.Release();
            _engine = null;
            AudioStatistics.EngineStopped();
        }
    }

    public int CreateArchetype(byte[] file, ArchetypeOptions options, string name)
    {
        SoundArchetype? archetype = null;
        if (_engine != null)
        {
            DecodedSound? sound = SoundDecoder.Decode(file, out string? failure);
            if (sound == null)
            {
                Log.Warning($"SoundMgr:Couldn't load wav file <{name}>: {failure}.");
                AudioStatistics.DecodeFailed();
            }
            else
            {
                archetype = SoundArchetype.Create(sound, 0, (uint)(sound.Samples.Length / Math.Max(sound.FrameBytes, 1)), options,
                    _threeDByDefault);
                if (archetype == null)
                {
                    Log.Warning($"SoundMgr:Couldn't load wav file <{name}>.");
                }
            }
        }
        if (archetype == null)
        {
            Log.Warning($"SoundMgr:Couldn't create archetype {_nextArchetype}.");
            AudioStatistics.ArchetypeFailed();
            return InvalidArchetype;
        }
        int index = _nextArchetype++;
        _archetypes.Add(index, archetype);
        AudioStatistics.ArchetypeCreated();
        return index;
    }

    public void DestroyArchetype(int index)
    {
        if (!_archetypes.Remove(index))
        {
            return;
        }
        for (int instanceIndex = _playList.Count - 1; instanceIndex >= 0; instanceIndex--)
        {
            if (_playList[instanceIndex].SourceArchetype == index)
            {
                Drop(instanceIndex, _releasedOutside);
            }
        }
    }

    public SoundArchetype? GetArchetype(int index) => _archetypes.GetValueOrDefault(index);

    public void SetEarOrientation(Vector3 front, Vector3 top)
    {
        _earFront = Mirror(-front);
        _earTop = Mirror(top);
    }

    public void SetEarPosition(Vector3 position) => _earPosition = Mirror(position);

    public void SetEarVelocity(Vector3 velocity) => _earVelocity = Mirror(velocity);

    public (Vector3 Front, Vector3 Top, Vector3 Position, Vector3 Velocity) Ear =>
        (-Mirror(_earFront), Mirror(_earTop), Mirror(_earPosition), Mirror(_earVelocity));

    public bool SetMasterReverb(uint environment, float volume, float decay, float damping)
    {
        if (_engine == null)
        {
            return false;
        }
        _reverb = (environment < Reverb.EnvironmentCount ? environment : 0, Math.Clamp(volume, 0.0f, 1.0f),
            Math.Clamp(decay, 0.1f, 100.0f), Math.Clamp(damping, 0.0f, 2.0f));
        if ((_requestedOptions & DeviceOptions.UseEax) != 0 && _engine.SetReverb(_reverb.Environment, _reverb.Volume, _reverb.Decay, _reverb.Damping))
        {
            _deviceOptions |= DeviceOptions.UseEax;
            return true;
        }
        return false;
    }

    public (uint Environment, float Volume, float Decay, float Damping) MasterReverb => _reverb;

    public void RemoveSound(nuint id)
    {
        int index = Find(id);
        if (index >= 0)
        {
            Drop(index, _releasedOutside);
        }
    }

    public void StopAll()
    {
        for (int index = _playList.Count - 1; index >= 0; index--)
        {
            Drop(index, _releasedOutside);
        }
    }

    public void PauseSound(nuint id)
    {
        int index = Find(id);
        if (index >= 0)
        {
            _playList[index].Voice.Stop();
        }
    }

    public void ResumeSound(nuint id)
    {
        int index = Find(id);
        if (index >= 0)
        {
            _playList[index].Voice.Start();
        }
    }

    public void Update(ReadOnlySpan<SoundSourceState> sources, uint now, List<nuint> started, List<nuint> released)
    {
        _currentTime = now;
        released.AddRange(_releasedOutside);
        _releasedOutside.Clear();

        for (int index = _playList.Count - 1; index >= 0; index--)
        {
            if (IndexOf(sources, _playList[index].Id) < 0)
            {
                Drop(index, released);
            }
        }

        List<SoundInstance> newInstances = [];
        uint playing = 0;
        for (int listIndex = 0; listIndex < sources.Length; listIndex++)
        {
            ref readonly SoundSourceState sound = ref sources[listIndex];
            int existing = Find(sound.Id);
            if (playing < _maxChannels && sound.Has(SourceFlags.IsOn) && NeedToPlay(sound))
            {
                if (existing >= 0)
                {
                    SoundInstance instance = _playList[existing];
                    instance.SourceArchetype = sound.Archetype;
                    UpdateCachedValues(instance, sound);
                    if (InRange(instance, sound))
                    {
                        playing++;
                    }
                    else
                    {
                        Drop(existing, released);
                    }
                }
                else if (IsAudible(sound))
                {
                    SoundInstance? instance = CreateInstance(sound);
                    if (instance != null)
                    {
                        playing++;
                        newInstances.Add(instance);
                        started.Add(sound.Id);
                    }
                }
            }
            else if (existing >= 0)
            {
                Drop(existing, released);
                if (_extraDebugInfo)
                {
                    Log.Notice(playing < _maxChannels
                        ? $"Had to stop instance of arch {sound.Archetype} because it is no longer playing."
                        : $"Had to stop instance of arch {sound.Archetype} because max channels was exceeded.");
                }
            }
            else if (_extraDebugInfo)
            {
                Log.Notice(playing < _maxChannels
                    ? $"Ignoring instance of arch {sound.Archetype} because it is no longer playing."
                    : $"Ignoring instance of arch {sound.Archetype} because max channels was exceeded.");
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
        foreach (SoundInstance instance in _playList)
        {
            ApplyParameters(instance, sources[IndexOf(sources, instance.Id)], listener);
        }

        foreach (SoundInstance instance in _playList)
        {
            ref readonly SoundSourceState sound = ref sources[IndexOf(sources, instance.Id)];
            bool looping = sound.Has(SourceFlags.Looping);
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
                Log.Warning($"SoundMgr:Couldn't start an instance of archetype {sound.Archetype}.");
                AudioStatistics.VoiceFailed();
            }
        }
    }

    private Vector3 Mirror(Vector3 vector) => vector with { Z = vector.Z * _handedness };

    private int Find(nuint id)
    {
        for (int index = 0; index < _playList.Count; index++)
        {
            if (_playList[index].Id == id)
            {
                return index;
            }
        }
        return -1;
    }

    private static int IndexOf(ReadOnlySpan<SoundSourceState> sources, nuint id)
    {
        for (int index = 0; index < sources.Length; index++)
        {
            if (sources[index].Id == id)
            {
                return index;
            }
        }
        return -1;
    }

    private void Drop(int index, List<nuint> released)
    {
        SoundInstance instance = _playList[index];
        _playList.RemoveAt(index);
        instance.Dispose();
        released.Add(instance.Id);
    }

    private static int InstanceDuration(SoundArchetype archetype, in SoundSourceState sound)
    {
        int duration = (int)archetype.DurationMilliseconds;
        if (archetype.HasFrequencyControl && sound.Has(SourceFlags.HasFrequency) && sound.Frequency != 0)
        {
            duration = (int)(archetype.DurationMilliseconds / FrequencyFactor(sound.Frequency));
        }
        return duration;
    }

    private static float FrequencyFactor(float frequency) => (float)Math.Pow(2.0, Math.Clamp(frequency, -100.0f, 100.0f) * 0.01f);

    private bool Finished(in SoundSourceState sound)
    {
        if (sound.Has(SourceFlags.Looping))
        {
            return false;
        }
        if (!_archetypes.TryGetValue(sound.Archetype, out SoundArchetype? archetype))
        {
            return true;
        }
        return _currentTime > unchecked((uint)InstanceDuration(archetype, sound) + sound.StartTime);
    }

    private bool NeedToPlay(in SoundSourceState sound) => !Finished(sound) && _currentTime >= sound.StartTime;

    private void UpdateCachedValues(SoundInstance instance, in SoundSourceState sound)
    {
        if (!sound.Has(SourceFlags.ThreeD))
        {
            return;
        }
        instance.CachedPosition = sound.Has(SourceFlags.HasPosition) ? Mirror(sound.Position) : _earPosition;
        instance.CachedMax = sound.MaxDistance;
        instance.CachedMin = sound.MinDistance;
        instance.CachedMaxSquared = instance.CachedMax * instance.CachedMax;
        instance.CachedMinSquared = instance.CachedMin * instance.CachedMin;
        instance.CachedSoundPan = instance.CachedPosition - _earPosition;
        instance.CachedDistanceSquared = instance.CachedSoundPan.LengthSquared();
    }

    private static bool InRange(SoundInstance instance, in SoundSourceState sound) =>
        !sound.Has(SourceFlags.ThreeD) || !instance.Archetype.MutesAtMaxDistance || instance.CachedDistanceSquared < instance.CachedMaxSquared;

    private bool IsAudible(in SoundSourceState sound)
    {
        if (!sound.Has(SourceFlags.ThreeD))
        {
            return true;
        }
        if (!_archetypes.TryGetValue(sound.Archetype, out SoundArchetype? archetype))
        {
            return false;
        }
        if ((archetype.Options & ArchetypeOptions.MuteAtMaxDistance) == 0)
        {
            return true;
        }
        Vector3 position = sound.Has(SourceFlags.HasPosition) ? Mirror(sound.Position) : _earPosition;
        float maxDistance = sound.Has(SourceFlags.HasMaxDistance) ? sound.MaxDistance : float.MaxValue;
        return (position - _earPosition).LengthSquared() < maxDistance * maxDistance;
    }

    private SoundInstance? CreateInstance(in SoundSourceState sound)
    {
        if (_archetypes.TryGetValue(sound.Archetype, out SoundArchetype? archetype) && _engine != null)
        {
            Voice? voice = _engine.CreateVoice(archetype.Channels, archetype.SamplesPerSecond, archetype.BitsPerSample);
            if (voice != null)
            {
                SoundInstance instance = new(sound.Id, archetype, sound.Archetype, voice);
                UpdateCachedValues(instance, sound);
                return instance;
            }
            Log.Warning($"SoundMgr:Couldn't create a voice for archetype {sound.Archetype}.");
            AudioStatistics.VoiceFailed();
        }
        if (sound.Archetype != InvalidArchetype)
        {
            Log.Warning($"SoundMgr:Couldn't create an instance of archetype {sound.Archetype}.");
        }
        return null;
    }

    private void ApplyParameters(SoundInstance instance, in SoundSourceState sound, in SoundListener listener)
    {
        if (sound.Has(SourceFlags.HasApplyMode) && sound.ApplyMode is not (0 or 1))
        {
            Log.Warning("Invalid apply mode specified");
        }

        float attenuation = sound.Attenuation;
        bool was3D = instance.Is3D;
        bool is3D = sound.Has(SourceFlags.ThreeD);
        instance.Is3D = is3D;
        bool positioned = false;

        if (is3D)
        {
            if (instance.Archetype.Is3D)
            {
                positioned = true;
                if (!was3D)
                {
                    instance.HeadRelative = false;
                }
                if (sound.Has(SourceFlags.HasSoundMode))
                {
                    if (sound.SoundMode is not (0 or 1))
                    {
                        Log.Warning("Invalid sound mode specified.");
                    }
                    instance.HeadRelative = sound.SoundMode == 1;
                }
                if (sound.Has(SourceFlags.HasCone))
                {
                    instance.ConeInsideAngle = Math.Min(sound.ConeInside, 360u);
                    instance.ConeOutsideAngle = Math.Min(sound.ConeOutside, 360u);
                    instance.ConeOrientation = Mirror(sound.ConeOrientation);
                    instance.ConeOutsideVolume = (int)Math.Clamp(sound.ConeOutsideAttenuation * 100.0f, MinVolume, MaxVolume);
                }
                if (sound.Has(SourceFlags.HasVelocity))
                {
                    instance.Velocity = Mirror(sound.Velocity);
                }
                instance.CachedMin = Math.Clamp(instance.CachedMin, 1.0f, 1000000000.0f);
                instance.CachedMax = Math.Clamp(instance.CachedMax, 1.0f, 1000000000.0f);
            }
            else
            {
                float distance = MathF.Sqrt(instance.CachedDistanceSquared);
                if (instance.CachedDistanceSquared > instance.CachedMinSquared)
                {
                    float minDistance = instance.CachedMin;
                    attenuation += (float)(10.0 * Math.Log10(minDistance / ((distance - minDistance) * RolloffFactor + minDistance)));
                }
                if (instance.Archetype.IsPan && distance > 0.0f)
                {
                    Vector3 right = Vector3.Cross(_earTop, _earFront);
                    instance.CachedSoundPan /= distance;
                    instance.Pan = (int)(Vector3.Dot(instance.CachedSoundPan, right) * _maxPan);
                }
            }
        }
        else if (instance.Archetype.IsPan && sound.Has(SourceFlags.HasPan))
        {
            instance.Pan = Math.Clamp(sound.Pan, MinPan, MaxPan);
        }

        if (_archetypes.TryGetValue(sound.Archetype, out SoundArchetype? archetype))
        {
            if (instance.HasFrequencyControl)
            {
                float pitch = sound.Has(SourceFlags.HasFrequency) ? sound.Frequency : 0.0f;
                uint frequency = (uint)(FrequencyFactor(pitch) * archetype.SamplesPerSecond);
                frequency = Math.Clamp(frequency, MinFrequency, MaxFrequency);
                instance.FrequencyRatio = (float)frequency / instance.Archetype.SamplesPerSecond;
            }
            float total = (archetype.BaseAttenuation + attenuation) * 100.0f;
            instance.Volume = (int)Math.Clamp(total, MinVolume, MaxVolume);
        }
        instance.Voice.SetVolume(instance.Volume);

        float reverbSend = 0.0f;
        if ((_deviceOptions & DeviceOptions.UseEax) != 0)
        {
            if (sound.Has(SourceFlags.HasReverbMix))
            {
                instance.ReverbMix = sound.ReverbMix;
            }
            reverbSend = instance.ReverbMix;
        }

        if (positioned)
        {
            SoundEmitter emitter = new()
            {
                Position = instance.CachedPosition,
                Velocity = instance.Velocity,
                MinDistance = instance.CachedMin,
                MaxDistance = instance.CachedMax,
                MuteAtMaxDistance = instance.Archetype.MutesAtMaxDistance,
                HeadRelative = instance.HeadRelative,
                ConeInsideAngle = instance.ConeInsideAngle,
                ConeOutsideAngle = instance.ConeOutsideAngle,
                ConeOrientation = instance.ConeOrientation,
                ConeOutsideVolume = instance.ConeOutsideVolume,
            };
            instance.Voice.Apply3D(listener, emitter, instance.FrequencyRatio, reverbSend);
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
        if (!_archetypes.TryGetValue(sound.Archetype, out SoundArchetype? archetype))
        {
            return false;
        }

        uint milliseconds = unchecked(_currentTime - sound.StartTime);
        if (instance.HasFrequencyControl)
        {
            float factor = sound.Has(SourceFlags.HasFrequency) ? FrequencyFactor(sound.Frequency) : 1.0f;
            milliseconds = (uint)(milliseconds * factor);
        }

        uint offset = (uint)(milliseconds * (double)SecondsPerMillisecond * archetype.SamplesPerSecond);
        if (sound.Has(SourceFlags.Looping))
        {
            (uint loopStart, uint loopEnd) = archetype.LoopRegion;
            if (offset >= loopEnd)
            {
                offset = loopStart + (offset - loopStart) % (loopEnd - loopStart);
            }
        }

        bool starts = offset < archetype.SampleCount && offset < instance.Archetype.SampleCount;
        if (starts && _extraDebugInfo && !sound.Has(SourceFlags.Looping))
        {
            Log.Notice($"Setting start offset {offset * archetype.FrameBytes} for non-looping instance of {sound.Archetype}.");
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
            (uint loopStart, uint loopEnd) = archetype.LoopRegion;
            submitted = voice.Submit(archetype.Samples, archetype.Samples.Length, playBegin: beginSample,
                loopBegin: loopStart, loopLength: loopEnd - loopStart, loopCount: Interop.XAudio2Library.LoopInfinite);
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

    private void ReportOptions()
    {
        Log.Notice($"SoundMgr:2D HW{((_requestedOptions & DeviceOptions.Use2DHardware) != 0 ? "" : " NOT")} requested and DISABLED with 0 HW buffers available.");
        Log.Notice($"SoundMgr:3D HW{((_requestedOptions & DeviceOptions.Use3DHardware) != 0 ? "" : " NOT")} requested and DISABLED with 0 3D HW buffers available.");
        if ((_deviceOptions & DeviceOptions.Software3DFull) != 0)
        {
            Log.Notice("SoundMgr:Using Full Algorithm for DSound3D SW buffers.");
        }
        else if ((_deviceOptions & DeviceOptions.Software3DLight) != 0)
        {
            Log.Notice("SoundMgr:Using Light Algorithm for DSound3D SW buffers.");
        }
        else if ((_deviceOptions & DeviceOptions.Software3DBasic) != 0)
        {
            Log.Notice("SoundMgr:Using Basic Algorithm for DSound3D SW buffers.");
        }
        else if ((_deviceOptions & DeviceOptions.Software3DUserDefined) != 0)
        {
            Log.Notice("SoundMgr:Using User Default for DSound3D SW buffers.");
        }
        if ((_deviceOptions & DeviceOptions.RightHanded) != 0)
        {
            Log.Notice("SoundMgr:Using Right Handed Coordinates.");
        }
        if ((_deviceOptions & DeviceOptions.CreateAll2DInSoftware) != 0)
        {
            Log.Notice("SoundMgr:Forcing all 2D buffers to SW.");
        }
        if (_neverSetStartPosition)
        {
            Log.Notice("SoundMgr:Offsetting start times disabled.");
        }
        if (_extraDebugInfo)
        {
            Log.Notice("SoundMgr:Extra debug info enabled.");
        }
        Log.Notice($"SoundMgr:EAX {((_deviceOptions & DeviceOptions.UseEax) != 0 ? "ENABLED" : "DISABLED")}.");
        Log.Notice($"SoundMgr:Max channels set to {_maxChannels}.");
    }
}
