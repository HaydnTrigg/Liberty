using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Platform;

namespace Liberty.Client.Audio;

public sealed class ClientSoundManager
{
    [AllowNull]
    internal static ClientSoundManager Current
    {
        get => s_current ?? throw new InvalidOperationException("The client has no sound manager.");
        set => s_current = value;
    }

    internal static bool IsAvailable => s_current != null;

    private static ClientSoundManager? s_current;

    private readonly global::Liberty.Audio.SoundManager _audio = new();
    private bool _running = false;
    private bool _rightHanded;
    private readonly List<ISoundSource> _activeSounds = new();
    private readonly SortedDictionary<nuint, ISoundSource> _soundsWithInstance = new();
    private global::Liberty.Audio.SoundSourceState[] _states = new global::Liberty.Audio.SoundSourceState[32];
    private readonly global::System.Collections.Generic.List<nuint> _started = new();
    private readonly global::System.Collections.Generic.List<nuint> _released = new();
    private readonly global::System.Collections.Generic.Dictionary<nuint, ISoundSource> _listedSoundsById = new();

    private static global::System.Numerics.Vector3 ToAudio(in Vector value)
    {
        return new global::System.Numerics.Vector3(value.X, value.Y, value.Z);
    }

    private static Vector ToVector(global::System.Numerics.Vector3 value)
    {
        return new Vector(value.X, value.Y, value.Z);
    }

    private readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<ISoundSource, global::System.Runtime.CompilerServices.StrongBox<nuint>> _ids = new();
    private nuint _lastId;

    private nuint IdOf(ISoundSource sound)
    {
        return _ids.GetValue(sound, _ => new(++_lastId)).Value;
    }

    private static byte[] ReadWhole(global::Liberty.Files.FileSystems.FileSystem file)
    {
        uint size = file.GetSize(0, out _);
        if (size == 0 || size == global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            return global::System.Array.Empty<byte>();
        }
        byte[] contents = new byte[size];
        file.SetPosition(0, 0, null, global::Liberty.Files.FileSystems.MoveMethod.Begin, out _);
        if (!file.Read(0, contents, out uint read) || read != size)
        {
            return global::System.Array.Empty<byte>();
        }
        return contents;
    }

    public void SetMasterReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
        if (_running)
        {
            _audio.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public void GetMasterReverb(out EaxEnvironment environment, out float volume, out float decay, out float damping)
    {
        (environment, volume, decay, damping) = _audio.MasterReverb;
    }

    public void SetEarOrientation(in Matrix3 orientation)
    {
        Vector top = orientation.GetJ();
        Vector front = orientation.GetK();
        SetEarOrientation(front, top);
    }

    private void SetEarOrientation(in Vector front, in Vector top)
    {
        _audio.SetEarOrientation(ToAudio(front), ToAudio(top));
    }

    public void SetEarPosition(in Vector position)
    {
        _audio.SetEarPosition(ToAudio(position));
    }

    public void SetEarVelocity(in Vector velocity)
    {
        _audio.SetEarVelocity(ToAudio(velocity));
    }

    public void SetEarDopplerFactor(float factor)
    {
        _audio.DopplerFactor = factor;
    }

    public void SetEarRolloffFactor(float factor)
    {
        _audio.RolloffFactor = factor;
    }

    public void GetEarOrientation(out Matrix3 orientation)
    {
        GetEarOrientation(out Vector front, out Vector top);

        float handedness = _rightHanded ? -1.0f : 1.0f;
        Vector earFront = new(-front.X, -front.Y, -front.Z * handedness);
        Vector earTop = new(top.X, top.Y, top.Z * handedness);
        Vector right = _rightHanded ? Vector.Cross(earFront, earTop) : Vector.Cross(earTop, earFront);
        right.Z *= handedness;
        orientation = default;
        orientation.SetI(right);
        orientation.SetJ(top);
        orientation.SetK(front);
    }

    private void GetEarOrientation(out Vector front, out Vector top)
    {
        var ear = _audio.Ear;
        front = ToVector(ear.Front);
        top = ToVector(ear.Top);
    }

    public Vector GetEarPosition()
    {
        return ToVector(_audio.Ear.Position);
    }

    public int CreateArchetype(global::Liberty.Files.FileSystems.FileSystem? file, global::Liberty.Audio.ArchetypeOptions options)
    {
        if (!_running || file == null)
        {
            return global::Liberty.Audio.SoundManager.InvalidArchetype;
        }
        string name = file.GetFileName();
        byte[] contents = ReadWhole(file);
        return _audio.CreateArchetype(contents, options, name);
    }

    public void DestroyArchetype(int archetype)
    {
        _audio.DestroyArchetype(archetype);
    }

    public global::Liberty.Audio.SoundArchetype? GetArchetype(int archetype)
    {
        if (archetype == global::Liberty.Audio.SoundManager.InvalidArchetype)
        {
            return null;
        }
        return _audio.GetArchetype(archetype);
    }

    public void RemoveActiveSound(ISoundSource sound)
    {
        if (_running)
        {
            _audio.RemoveSound(IdOf(sound));
        }
        _activeSounds.RemoveAll(listed =>
        {
            if (!ReferenceEquals(listed, sound))
            {
                return false;
            }
            listed.Release();
            return true;
        });
    }

    public void SetActiveSounds(ISoundSource?[] sounds, uint count)
    {
        ClearActiveSounds();
        if (count == 0)
        {
            if (_running)
            {
                _audio.StopAll();
            }
            return;
        }
        for (uint soundIndex = 0; soundIndex < count; soundIndex++)
        {
            if (sounds[soundIndex] is not ISoundSource sound)
            {
                return;
            }
            _activeSounds.Add(sound);
            sound.AddRef();
        }
    }

    public uint GetPlayingSoundCount()
    {
        return _running ? (uint)_audio.PlayingCount : 0;
    }

    private void ClearActiveSounds()
    {
        foreach (var sound in _activeSounds)
        {
            sound.Release();
        }
        _activeSounds.Clear();
    }

    private void ReleaseInstanced()
    {
        foreach (ISoundSource sound in _soundsWithInstance.Values)
        {
            sound.Release();
        }
        _soundsWithInstance.Clear();
    }

    public void PauseSound(ISoundSource sound)
    {
        if (_running)
        {
            _audio.PauseSound(IdOf(sound));
        }
    }

    public void ResumeSound(ISoundSource sound)
    {
        if (_running)
        {
            _audio.ResumeSound(IdOf(sound));
        }
    }

    public bool Startup()
    {
        if (_running)
        {
            return false;
        }

        global::Liberty.Audio.SoundManagerOptions settings = ReadSoundOptions();
        _rightHanded = settings.RightHanded;
        if (!_audio.Startup(settings))
        {
            GameLog.Warning("SoundManager: failed to start the audio engine.");
            return false;
        }
        _running = true;
        return true;
    }

    public void Shutdown()
    {
        ClearActiveSounds();
        if (_running)
        {
            _running = false;
            _audio.Shutdown();
        }
        ReleaseInstanced();
    }

    public uint GetCurrentTimeMilliseconds()
    {
        return global::Liberty.Platform.FrameClock.FixedFrameSeconds > 0
            ? (uint)(global::Liberty.Client.Common.FrameTiming.GetTotalTime() * 1000.0)
            : (uint)Environment.TickCount64;
    }

    private global::Liberty.Audio.SoundSourceState Snapshot(ISoundSource sound)
    {
        global::Liberty.Audio.SoundSourceState state = default;
        state.Id = IdOf(sound);
        state.Archetype = sound.GetArchetype();
        state.IsOn = sound.IsOn();
        if (state.IsOn)
        {
            state.StartTime = sound.GetStartTime();
        }
        state.Is3D = sound.Is3D();
        state.IsLooping = sound.IsLooping();
        state.Attenuation = sound.GetAttenuation(out float attenuation) ? attenuation : 0.0f;
        state.Position = sound.GetPosition(out Vector position) ? ToAudio(position) : null;
        state.MaxDistance = sound.GetMaxDistance(out float maxDistance) ? maxDistance : null;
        state.MinDistance = sound.GetMinDistance(out float minDistance) ? minDistance : 10.0f;
        state.HeadRelative = sound.GetHeadRelative(out bool headRelative) ? headRelative : null;

        if (sound.GetConeAngles(out uint insideAngle, out uint outsideAngle))
        {
            Vector orientation = sound.GetConeOrientation(out Vector coneOrientation) ? coneOrientation : new(0, 0, 0);
            float outsideAttenuation = sound.GetConeOutsideAttenuation(out float coneAttenuation) ? coneAttenuation : 0.0f;
            state.Cone = new(insideAngle, outsideAngle, ToAudio(orientation), outsideAttenuation);
        }

        state.Velocity = sound.GetVelocity(out Vector velocity) ? ToAudio(velocity) : null;
        state.Pan = sound.GetPan(out int pan) ? pan : null;
        state.Frequency = sound.GetFrequency(out float frequency) ? frequency : null;
        state.ReverbMix = sound.GetReverbMix(out float reverbMix) ? reverbMix : null;
        return state;
    }

    public void Update()
    {
        if (!_running)
        {
            return;
        }
        uint now = (uint)Environment.TickCount64;

        int count = _activeSounds.Count;
        if (_states.Length < count)
        {
            _states = new global::Liberty.Audio.SoundSourceState[global::System.Math.Max(count, _states.Length * 2)];
        }
        _listedSoundsById.Clear();
        for (int soundIndex = 0; soundIndex < count; soundIndex++)
        {
            _states[soundIndex] = Snapshot(_activeSounds[soundIndex]);
            _listedSoundsById[_states[soundIndex].Id] = _activeSounds[soundIndex];
        }
        _started.Clear();
        _released.Clear();
        _audio.Update(new global::System.ReadOnlySpan<global::Liberty.Audio.SoundSourceState>(_states, 0, count), now, _started, _released);

        foreach (nuint id in _released)
        {
            if (_soundsWithInstance.Remove(id, out ISoundSource? sound))
            {
                sound.Release();
            }
        }
        foreach (nuint id in _started)
        {
            ISoundSource sound = _listedSoundsById[id];
            if (_soundsWithInstance.TryAdd(id, sound))
            {
                sound.AddRef();
            }
            sound.Start();
        }
    }

    private static global::Liberty.Audio.SoundManagerOptions ReadSoundOptions()
    {
        global::Liberty.Files.Profile.ProfileFile? profile = global::Liberty.Files.Profile.ProfileFile.Dacom;
        global::Liberty.Files.Profile.ProfileSection? audioProperties = profile?.Section("AudioProperties");
        global::Liberty.Files.Profile.ProfileSection? soundManager = profile?.Section("SoundManager");

        bool useEax = ReadSwitch(audioProperties, "useEAX", false);

        EaxEnvironment reverbEnvironment = (EaxEnvironment)GetUnsigned(audioProperties, "reverbBaseEnvironment", (uint)EaxEnvironment.Generic);
        float reverbVolume = GetFloat(audioProperties, "reverbMasterVolume", 0.0f);
        float reverbDecay = GetFloat(audioProperties, "reverbDecayTime", 0.1f);
        float reverbDamping = GetFloat(audioProperties, "reverbDamping", 1.0f);

        string algorithm = soundManager?.GetValue("3D_SW_Algorithm") ?? "LIGHT";
        global::Liberty.Audio.SoftwareAlgorithm? softwareAlgorithm = algorithm.ToUpperInvariant() switch
        {
            "FULL" => global::Liberty.Audio.SoftwareAlgorithm.Full,
            "LIGHT" => global::Liberty.Audio.SoftwareAlgorithm.Light,
            "BASIC" => global::Liberty.Audio.SoftwareAlgorithm.Basic,
            "USER" => global::Liberty.Audio.SoftwareAlgorithm.User,
            "NONE" => global::Liberty.Audio.SoftwareAlgorithm.None,
            _ => null,
        };

        bool useHardware = !ReadSwitch(soundManager, "useNoHW", false);
        bool rightHanded = ReadSwitch(soundManager, "rightHandedCoordinates", true);
        bool createAll2DInSoftware = ReadSwitch(soundManager, "createAll2DInSoftware", false);

        uint maxChannels = GetUnsigned(soundManager, "maxSoundChannels", 0);

        bool use2DHardware = ReadSwitch(soundManager, "use2DHW", useHardware);
        bool use3DHardware = ReadSwitch(soundManager, "use3DHW", useHardware);

        bool neverSetStartPosition = GetUnsigned(soundManager, "NEVER_SET_START_POS", 0) != 0;
        bool extraDebugInfo = GetUnsigned(soundManager, "DISPLAY_EXTRA_DEBUG_INFO", 0) != 0;

        float maxPan = (float)(100 * GetUnsigned(soundManager, "max3DPan", 100));

        return new global::Liberty.Audio.SoundManagerOptions
        {
            Use2DHardware = use2DHardware,
            Use3DHardware = use3DHardware,
            UseEax = useEax,
            RightHanded = rightHanded,
            CreateAll2DInSoftware = createAll2DInSoftware,
            Algorithm = softwareAlgorithm,
            MaxChannels = maxChannels,
            NeverSetStartPosition = neverSetStartPosition,
            ExtraDebugInfo = extraDebugInfo,
            MaxPan = maxPan,
            ReverbEnvironment = reverbEnvironment,
            ReverbVolume = reverbVolume,
            ReverbDecay = reverbDecay,
            ReverbDamping = reverbDamping,
        };
    }

    private static bool ReadSwitch(global::Liberty.Files.Profile.ProfileSection? section, string key, bool defaultValue)
    {
        return GetUnsigned(section, key, defaultValue ? 1u : 0u) != 0;
    }

    private static uint GetUnsigned(global::Liberty.Files.Profile.ProfileSection? section, string key, uint defaultValue)
    {
        return section != null ? section.GetUnsigned(key, defaultValue) : defaultValue;
    }

    private static float GetFloat(global::Liberty.Files.Profile.ProfileSection? section, string key, float defaultValue)
    {
        return section != null ? section.GetFloat(key, defaultValue) : defaultValue;
    }
}
