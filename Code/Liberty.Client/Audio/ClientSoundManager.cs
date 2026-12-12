using System;
using System.Collections.Generic;

namespace Liberty.Client.Audio;

public sealed class ClientSoundManager
{
    internal static ClientSoundManager? Current { get; set; }

    internal const uint Use2DHardware = 1;
    internal const uint Use3DHardware = 2;
    internal const uint UseEax = 4;
    internal const uint UseRightHandedSystem = 16;
    internal const uint CreateAll2DInSoftware = 32;
    internal const uint Use3DSoftwareUserDefined = 64;
    internal const uint Use3DSoftwareBasic = 128;
    internal const uint Use3DSoftwareLight = 256;
    internal const uint Use3DSoftwareFull = 512;
    internal const uint UseNoHardware = 2048;

    private const uint SoftwareAlgorithms = Use3DSoftwareFull | Use3DSoftwareLight | Use3DSoftwareBasic | Use3DSoftwareUserDefined;

    private readonly global::Liberty.Audio.SoundManager _audio = new();
    private bool _running = false;
    private uint _requestedOptions;
    private readonly List<ISoundSource?> _activeSounds = new();
    private readonly SortedDictionary<nuint, ISoundSource?> _soundsWithInstance = new();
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

    public void SetMasterReverb(uint environment, float volume, float decay, float damping)
    {
        if (_running)
        {
            _audio.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public void GetMasterReverb(out uint environment, out float volume, out float decay, out float damping)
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

        bool rightHanded = (_requestedOptions & UseRightHandedSystem) != 0;
        float handedness = rightHanded ? -1.0f : 1.0f;
        Vector earFront = new(-front.X, -front.Y, -front.Z * handedness);
        Vector earTop = new(top.X, top.Y, top.Z * handedness);
        Vector right = rightHanded ? Vector.Cross(earFront, earTop) : Vector.Cross(earTop, earFront);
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
            listed!.Release();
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
            if (sounds[soundIndex] == null)
            {
                return;
            }
            _activeSounds.Add(sounds[soundIndex]);
            sounds[soundIndex]!.AddRef();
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
            sound!.Release();
        }
        _activeSounds.Clear();
    }

    private void ReleaseInstanced()
    {
        foreach (ISoundSource? sound in _soundsWithInstance.Values)
        {
            sound!.Release();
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

    public bool Startup(uint options)
    {
        if (options == 0)
        {
            GameLog.Error("SoundManager: startup options must be non-zero.");
            return false;
        }
        if (_running)
        {
            return false;
        }

        global::Liberty.Audio.SoundManagerOptions settings = ReadSoundOptions(options);
        _requestedOptions = (uint)settings.RequestedOptions;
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
        return (uint)Environment.TickCount64;
    }

    private global::Liberty.Audio.SoundSourceState Snapshot(ISoundSource sound)
    {
        global::Liberty.Audio.SoundSourceState state = default;
        state.Id = IdOf(sound);
        state.Archetype = sound.GetArchetype();
        if (sound.IsOn())
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.IsOn;
            state.StartTime = sound.GetStartTime();
        }
        if (sound.Is3D())
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.ThreeD;
        }
        if (sound.IsLooping())
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.Looping;
        }

        if (sound.GetApplyMode(out int mode))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasApplyMode;
            state.ApplyMode = mode;
        }

        float attenuation = 0.0f;
        if (sound.GetAttenuation(out float answered))
        {
            attenuation = answered;
        }
        state.Attenuation = attenuation;

        if (sound.GetPosition(out Vector position))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasPosition;
            state.Position = ToAudio(position);
        }
        state.MaxDistance = 500.0f;
        if (sound.GetMaxDistance(out float maxDistance))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasMaxDistance;
            state.MaxDistance = maxDistance;
        }
        state.MinDistance = 10.0f;
        if (sound.GetMinDistance(out float minDistance))
        {
            state.MinDistance = minDistance;
        }

        if (sound.GetSoundMode(out mode))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasSoundMode;
            state.SoundMode = mode;
        }

        if (sound.GetConeAngles(out uint insideAngle, out uint outsideAngle))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasCone;
            state.ConeInside = insideAngle;
            state.ConeOutside = outsideAngle;
            Vector orientation = new(0, 0, 0);
            if (sound.GetConeOrientation(out Vector coneOrientation))
            {
                orientation = coneOrientation;
            }
            state.ConeOrientation = ToAudio(orientation);
            float outsideAttenuation = 0.0f;
            if (sound.GetConeOutsideAttenuation(out float coneAttenuation))
            {
                outsideAttenuation = coneAttenuation;
            }
            state.ConeOutsideAttenuation = outsideAttenuation;
        }

        if (sound.GetVelocity(out Vector velocity))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasVelocity;
            state.Velocity = ToAudio(velocity);
        }

        if (sound.GetPan(out int pan))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasPan;
            state.Pan = pan;
        }

        if (sound.GetFrequency(out float frequency))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasFrequency;
            state.Frequency = frequency;
        }

        if (sound.GetReverbMix(out float reverbMix))
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.HasReverbMix;
            state.ReverbMix = reverbMix;
        }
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
            _states[soundIndex] = Snapshot(_activeSounds[soundIndex]!);
            _listedSoundsById[_states[soundIndex].Id] = _activeSounds[soundIndex]!;
        }
        _started.Clear();
        _released.Clear();
        _audio.Update(new global::System.ReadOnlySpan<global::Liberty.Audio.SoundSourceState>(_states, 0, count), now, _started, _released);

        foreach (nuint id in _released)
        {
            if (_soundsWithInstance.Remove(id, out ISoundSource? sound))
            {
                sound!.Release();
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

    private static global::Liberty.Audio.SoundManagerOptions ReadSoundOptions(uint options)
    {
        global::Liberty.Files.Profile.ProfileFile? profile = global::Liberty.Files.Profile.ProfileFile.Dacom;
        global::Liberty.Files.Profile.ProfileSection? audioProperties = profile?.Section("AudioProperties");
        global::Liberty.Files.Profile.ProfileSection? soundManager = profile?.Section("SoundManager");

        uint requested = options;
        if ((requested & UseNoHardware) != 0)
        {
            requested &= ~(Use2DHardware | Use3DHardware);
        }

        ReadOptionBit(audioProperties, "useEAX", UseEax, ref requested);

        uint reverbEnvironment = GetUnsigned(audioProperties, "reverbBaseEnvironment", 0);
        float reverbVolume = GetFloat(audioProperties, "reverbMasterVolume", 0.0f);
        float reverbDecay = GetFloat(audioProperties, "reverbDecayTime", 0.1f);
        float reverbDamping = GetFloat(audioProperties, "reverbDamping", 1.0f);

        string defaultAlgorithm;
        switch (requested & SoftwareAlgorithms)
        {
            case Use3DSoftwareFull:
                defaultAlgorithm = "FULL";
                break;
            case Use3DSoftwareLight:
                defaultAlgorithm = "LIGHT";
                break;
            case Use3DSoftwareBasic:
                defaultAlgorithm = "BASIC";
                break;
            default:
                defaultAlgorithm = "USER";
                break;
        }

        string algorithm = soundManager?.GetValue("3D_SW_Algorithm") ?? defaultAlgorithm;
        requested &= ~SoftwareAlgorithms;
        global::Liberty.Audio.SoftwareAlgorithm softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.User;
        if (string.Equals(algorithm, "FULL", StringComparison.OrdinalIgnoreCase))
        {
            requested |= Use3DSoftwareFull;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Full;
        }
        else if (string.Equals(algorithm, "LIGHT", StringComparison.OrdinalIgnoreCase))
        {
            requested |= Use3DSoftwareLight;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Light;
        }
        else if (string.Equals(algorithm, "BASIC", StringComparison.OrdinalIgnoreCase))
        {
            requested |= Use3DSoftwareBasic;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Basic;
        }
        else if (string.Equals(algorithm, "USER", StringComparison.OrdinalIgnoreCase))
        {
            requested |= Use3DSoftwareUserDefined;
        }
        else if (string.Equals(algorithm, "NONE", StringComparison.OrdinalIgnoreCase))
        {
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.None;
        }

        uint value = GetUnsigned(soundManager, "useNoHW", requested & UseNoHardware);
        if (value != 0)
        {
            requested &= ~(Use2DHardware | Use3DHardware);
        }

        ReadOptionBit(soundManager, "rightHandedCoordinates", UseRightHandedSystem, ref requested);
        ReadOptionBit(soundManager, "createAll2DInSoftware", CreateAll2DInSoftware, ref requested);

        uint maxChannels = GetUnsigned(soundManager, "maxSoundChannels", 0);

        ReadOptionBit(soundManager, "use2DHW", Use2DHardware, ref requested);
        ReadOptionBit(soundManager, "use3DHW", Use3DHardware, ref requested);

        bool neverSetStartPosition = GetUnsigned(soundManager, "NEVER_SET_START_POS", 0) != 0;
        bool extraDebugInfo = GetUnsigned(soundManager, "DISPLAY_EXTRA_DEBUG_INFO", 0) != 0;

        value = GetUnsigned(soundManager, "max3DPan", 100);
        float maxPan = (float)(100 * value);

        return new global::Liberty.Audio.SoundManagerOptions
        {
            RequestedOptions = (global::Liberty.Audio.DeviceOptions)requested,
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

    private static void ReadOptionBit(global::Liberty.Files.Profile.ProfileSection? section, string key, uint bit, ref uint options)
    {
        uint value = GetUnsigned(section, key, options & bit);
        if (value != 0)
        {
            options |= bit;
        }
        else
        {
            options &= ~bit;
        }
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
