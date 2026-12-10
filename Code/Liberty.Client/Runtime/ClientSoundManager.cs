
namespace Liberty.Client;

public sealed class ClientSoundManager
{
    private const uint SM_USE_2D_HARDWARE = 1;
    private const uint SM_USE_3D_HARDWARE = 2;
    private const uint SM_USE_EAX = 4;
    private const uint SM_USE_RIGHT_HANDED_SYSTEM = 16;
    private const uint SM_CREATE_ALL_2D_IN_SOFTWARE = 32;
    private const uint SM_USE_3D_SOFTWARE_USER_DEFINED = 64;
    private const uint SM_USE_3D_SOFTWARE_BASIC = 128;
    private const uint SM_USE_3D_SOFTWARE_LIGHT = 256;
    private const uint SM_USE_3D_SOFTWARE_FULL = 512;
    private const uint SM_USE_NO_HW = 2048;

    private const uint SoftwareAlgorithms = SM_USE_3D_SOFTWARE_FULL | SM_USE_3D_SOFTWARE_LIGHT | SM_USE_3D_SOFTWARE_BASIC | SM_USE_3D_SOFTWARE_USER_DEFINED;

    private readonly global::Liberty.Audio.SoundManager audio = new();
    private bool running = false;
    private uint requestedOptions;
    private readonly StdVector<ISoundSource?> activeSounds = new();
    private readonly StdMap<nuint, ISoundSource?> instanced = new();
    private global::Liberty.Audio.SoundSourceState[] states = new global::Liberty.Audio.SoundSourceState[32];
    private readonly global::System.Collections.Generic.List<nuint> started = new();
    private readonly global::System.Collections.Generic.List<nuint> released = new();
    private readonly global::System.Collections.Generic.Dictionary<nuint, ISoundSource> listed = new();

    private static global::System.Numerics.Vector3 ToAudio(in Vector v)
    {
        return new global::System.Numerics.Vector3(v.X, v.Y, v.Z);
    }

    private static Vector ToVector(global::System.Numerics.Vector3 v)
    {
        return new Vector(v.X, v.Y, v.Z);
    }

    private static nuint IdOf(ISoundSource sound)
    {
        return (nuint)ObjectSerial.Of(sound);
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

    public bool SetMasterReverb(uint environment, float volume, float decay, float damping)
    {
        return running && audio.SetMasterReverb(environment, volume, decay, damping);
    }

    public void GetMasterReverb(out uint environment, out float volume, out float decay, out float damping)
    {
        (environment, volume, decay, damping) = audio.MasterReverb;
    }

    public void SetEarOrientation(in Matrix3 orientation)
    {
        Vector top = orientation.GetJ();
        Vector front = orientation.GetK();
        SetEarOrientation(front, top);
    }

    private void SetEarOrientation(in Vector front, in Vector top)
    {
        audio.SetEarOrientation(ToAudio(front), ToAudio(top));
    }

    public void SetEarPosition(in Vector position)
    {
        audio.SetEarPosition(ToAudio(position));
    }

    public void SetEarVelocity(in Vector velocity)
    {
        audio.SetEarVelocity(ToAudio(velocity));
    }

    public void SetEarDopplerFactor(float factor)
    {
        audio.DopplerFactor = factor;
    }

    public void SetEarRolloffFactor(float factor)
    {
        audio.RolloffFactor = factor;
    }

    public void GetEarOrientation(out Matrix3 orientation)
    {
        GetEarOrientation(out Vector front, out Vector top);

        bool rightHanded = (requestedOptions & SM_USE_RIGHT_HANDED_SYSTEM) != 0;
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
        var ear = audio.Ear;
        front = ToVector(ear.Front);
        top = ToVector(ear.Top);
    }

    public Vector GetEarPosition()
    {
        return ToVector(audio.Ear.Position);
    }

    public int CreateArchetype(global::Liberty.Files.FileSystems.FileSystem? file, global::Liberty.Audio.ArchetypeOptions options)
    {
        if (!running || file == null)
        {
            return global::Liberty.Audio.SoundManager.InvalidArchetype;
        }
        string name = Text.Fit(file.GetFileName(), 128 - 1);
        byte[] contents = ReadWhole(file);
        return audio.CreateArchetype(contents, options, name);
    }

    public bool DestroyArchetype(int archetype)
    {
        return audio.DestroyArchetype(archetype);
    }

    public global::Liberty.Audio.SoundArchetype? GetArchetype(int archetype)
    {
        if (archetype == global::Liberty.Audio.SoundManager.InvalidArchetype)
        {
            return null;
        }
        return audio.GetArchetype(archetype);
    }

    public void RemoveActiveSound(ISoundSource sound)
    {
        if (running)
        {
            audio.RemoveSound(IdOf(sound));
        }
        for (var it = activeSounds.begin(); it != activeSounds.end();)
        {
            if (ReferenceEquals(it.Value, sound))
            {
                it.Value!.Release();
                it = activeSounds.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }

    public bool SetActiveSounds(ISoundSource?[] sounds, uint count)
    {
        ClearActiveSounds();
        if (count == 0)
        {
            if (running)
            {
                audio.StopAll();
            }
            return true;
        }
        for (uint i = 0; i < count; i++)
        {
            if (sounds[i] == null)
            {
                return false;
            }
            activeSounds.push_back(sounds[i]);
            sounds[i]!.AddRef();
        }
        return true;
    }

    public uint GetPlayingSoundCount()
    {
        return running ? (uint)audio.PlayingCount : 0;
    }

    private void ClearActiveSounds()
    {
        foreach (var sound in activeSounds)
        {
            sound!.Release();
        }
        activeSounds.clear();
    }

    private void ReleaseInstanced()
    {
        foreach (ref var entry in instanced)
        {
            entry.second!.Release();
        }
        instanced.clear();
    }

    public void PauseSound(ISoundSource sound)
    {
        if (running)
        {
            audio.PauseSound(IdOf(sound));
        }
    }

    public void ResumeSound(ISoundSource sound)
    {
        if (running)
        {
            audio.ResumeSound(IdOf(sound));
        }
    }

    public bool Startup(nint window, uint options)
    {
        if (options == 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Sound/ManagedSoundManager.cpp", 467,
                "SoundManager: startup options must be non-zero.\n");
            return false;
        }
        if (running)
        {
            return false;
        }

        global::Liberty.Audio.SoundManagerOptions settings = ReadSoundOptions(options);
        requestedOptions = (uint)settings.RequestedOptions;
        if (!audio.Startup(settings))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Sound/ManagedSoundManager.cpp", 478,
                "SoundManager: failed to start the audio engine.\n");
            return false;
        }
        running = true;
        return true;
    }

    public void Shutdown()
    {
        ClearActiveSounds();
        if (running)
        {
            running = false;
            audio.Shutdown();
        }
        ReleaseInstanced();
    }

    public uint GetCurrentTimeMs()
    {
        return CRuntime.GetTickCount();
    }

    private static global::Liberty.Audio.SoundSourceState Snapshot(ISoundSource sound)
    {
        global::Liberty.Audio.SoundSourceState state = default;
        state.Id = IdOf(sound);
        state.Archetype = sound.GetArchetype();
        if (sound.IsOn())
        {
            state.Flags |= global::Liberty.Audio.SourceFlags.On;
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
        if (!running)
        {
            return;
        }
        uint now = CRuntime.GetTickCount();

        int count = activeSounds.size();
        if (states.Length < count)
        {
            states = new global::Liberty.Audio.SoundSourceState[global::System.Math.Max(count, states.Length * 2)];
        }
        listed.Clear();
        for (int i = 0; i < count; i++)
        {
            states[i] = Snapshot(activeSounds[i]!);
            listed[states[i].Id] = activeSounds[i]!;
        }
        started.Clear();
        released.Clear();
        audio.Update(new global::System.ReadOnlySpan<global::Liberty.Audio.SoundSourceState>(states, 0, count), now, started, released);

        foreach (nuint id in released)
        {
            var found = instanced.find(id);
            if (found != instanced.end())
            {
                ISoundSource sound = found.Value.second!;
                instanced.erase(found);
                sound.Release();
            }
        }
        foreach (nuint id in started)
        {
            ISoundSource sound = listed[id];
            if (instanced.find(id) == instanced.end())
            {
                instanced[id] = sound;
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
        if ((requested & SM_USE_NO_HW) != 0)
        {
            requested &= ~(SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE);
        }

        ReadOptionBit(audioProperties, "useEAX", SM_USE_EAX, ref requested);

        uint reverbEnvironment = GetUnsigned(audioProperties, "reverbBaseEnvironment", 0);
        float reverbVolume = GetFloat(audioProperties, "reverbMasterVolume", 0.0f);
        float reverbDecay = GetFloat(audioProperties, "reverbDecayTime", 0.1f);
        float reverbDamping = GetFloat(audioProperties, "reverbDamping", 1.0f);

        string defaultAlgorithm;
        switch (requested & SoftwareAlgorithms)
        {
            case SM_USE_3D_SOFTWARE_FULL:
                defaultAlgorithm = "FULL";
                break;
            case SM_USE_3D_SOFTWARE_LIGHT:
                defaultAlgorithm = "LIGHT";
                break;
            case SM_USE_3D_SOFTWARE_BASIC:
                defaultAlgorithm = "BASIC";
                break;
            default:
                defaultAlgorithm = "USER";
                break;
        }

        string algorithm = soundManager?.GetValue("3D_SW_Algorithm") ?? defaultAlgorithm;
        requested &= ~SoftwareAlgorithms;
        global::Liberty.Audio.SoftwareAlgorithm softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.User;
        if (CRuntime.StrICmp("FULL", algorithm) == 0)
        {
            requested |= SM_USE_3D_SOFTWARE_FULL;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Full;
        }
        else if (CRuntime.StrICmp("LIGHT", algorithm) == 0)
        {
            requested |= SM_USE_3D_SOFTWARE_LIGHT;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Light;
        }
        else if (CRuntime.StrICmp("BASIC", algorithm) == 0)
        {
            requested |= SM_USE_3D_SOFTWARE_BASIC;
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.Basic;
        }
        else if (CRuntime.StrICmp("USER", algorithm) == 0)
        {
            requested |= SM_USE_3D_SOFTWARE_USER_DEFINED;
        }
        else if (CRuntime.StrICmp("NONE", algorithm) == 0)
        {
            softwareAlgorithm = global::Liberty.Audio.SoftwareAlgorithm.None;
        }

        uint value = GetUnsigned(soundManager, "useNoHW", requested & SM_USE_NO_HW);
        if (value != 0)
        {
            requested &= ~(SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE);
        }

        ReadOptionBit(soundManager, "rightHandedCoordinates", SM_USE_RIGHT_HANDED_SYSTEM, ref requested);
        ReadOptionBit(soundManager, "createAll2DInSoftware", SM_CREATE_ALL_2D_IN_SOFTWARE, ref requested);

        uint maxChannels = GetUnsigned(soundManager, "maxSoundChannels", 0);

        ReadOptionBit(soundManager, "use2DHW", SM_USE_2D_HARDWARE, ref requested);
        ReadOptionBit(soundManager, "use3DHW", SM_USE_3D_HARDWARE, ref requested);

        bool forceFrequencyControlToSoftware = GetUnsigned(soundManager, "FORCE_FREQ_CONTROL_TO_SW", 1) != 0;
        bool neverSetStartPosition = GetUnsigned(soundManager, "NEVER_SET_START_POS", 0) != 0;
        bool extraDebugInfo = GetUnsigned(soundManager, "DISPLAY_EXTRA_DEBUG_INFO", 0) != 0;

        value = GetUnsigned(soundManager, "max3DPan", 100);
        float maxPan = (float)(100 * value);

        return new global::Liberty.Audio.SoundManagerOptions
        {
            RequestedOptions = (global::Liberty.Audio.DeviceOptions)requested,
            Algorithm = softwareAlgorithm,
            MaxChannels = maxChannels,
            ForceFrequencyControlToSoftware = forceFrequencyControlToSoftware,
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
