using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Audio;
using Liberty.Client.Common;
using Liberty.Files.Profile;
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

    private readonly SoundManager _audio = new();
    private bool _running;
    private bool _rightHanded;
    private readonly List<Common.Sound.Source> _activeSounds = new();

    internal static global::System.Numerics.Vector3 ToAudio(in Vector value) => new(value.X, value.Y, value.Z);

    private static Vector ToVector(global::System.Numerics.Vector3 value) => new Vector(value.X, value.Y, value.Z);

    public void SetMasterReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
        if (_running)
        {
            _audio.SetMasterReverb(new(environment, volume, decay, damping));
        }
    }

    public void GetMasterReverb(out EaxEnvironment environment, out float volume, out float decay, out float damping) =>
        (environment, volume, decay, damping) = _audio.MasterReverb;

    public void SetEarOrientation(in Matrix3 orientation)
    {
        Vector top = orientation.GetJ();
        Vector front = orientation.GetK();
        SetEarOrientation(front, top);
    }

    private void SetEarOrientation(in Vector front, in Vector top) => _audio.SetEarOrientation(ToAudio(front), ToAudio(top));

    public void SetEarPosition(in Vector position) => _audio.SetEarPosition(ToAudio(position));

    public void SetEarVelocity(in Vector velocity) => _audio.SetEarVelocity(ToAudio(velocity));

    public void SetEarDopplerFactor(float factor) => _audio.DopplerFactor = factor;

    public void SetEarRolloffFactor(float factor) => _audio.RolloffFactor = factor;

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

    public Vector GetEarPosition() => ToVector(_audio.Ear.Position);

    public SoundArchetype? CreateArchetype(byte[] contents, string name, ArchetypeOptions options) =>
        _running ? _audio.CreateArchetype(contents, options, name) : null;

    public void DestroyArchetype(SoundArchetype archetype) => _audio.DestroyArchetype(archetype);

    public void RemoveActiveSound(Common.Sound.Source sound)
    {
        if (_running)
        {
            _audio.RemoveSound(sound);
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

    public void SetActiveSounds(IReadOnlyList<Common.Sound.Source> sounds)
    {
        ClearActiveSounds();
        if (sounds.Count == 0)
        {
            if (_running)
            {
                _audio.StopAll();
            }
            return;
        }
        for (int soundIndex = 0; soundIndex < sounds.Count; soundIndex++)
        {
            Common.Sound.Source sound = sounds[soundIndex];
            _activeSounds.Add(sound);
            sound.AddRef();
        }
    }

    public uint GetPlayingSoundCount() => _running ? (uint)_audio.PlayingCount : 0;

    private void ClearActiveSounds()
    {
        foreach (var sound in _activeSounds)
        {
            sound.Release();
        }
        _activeSounds.Clear();
    }

    public void PauseSound(Common.Sound.Source sound)
    {
        if (_running)
        {
            SoundManager.PauseSound(sound);
        }
    }

    public void ResumeSound(Common.Sound.Source sound)
    {
        if (_running)
        {
            SoundManager.ResumeSound(sound);
        }
    }

    public bool Startup()
    {
        if (_running)
        {
            return false;
        }

        SoundManagerOptions settings = ReadSoundOptions();
        _rightHanded = settings.RightHanded;
        if (!_audio.Startup(settings))
        {
            Log.Warning("SoundManager: failed to start the audio engine.");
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
    }

    public uint GetCurrentTimeMilliseconds() =>
        FrameClock.FixedFrameSeconds > 0
            ? (uint)(FrameTiming.TotalTime * 1000.0)
            : (uint)Environment.TickCount64;

    public void Update()
    {
        if (!_running)
        {
            return;
        }
        _audio.Update(_activeSounds, GetCurrentTimeMilliseconds());
    }

    private static SoundManagerOptions ReadSoundOptions()
    {
        ProfileSection audioProperties = ProfileFile.Dacom.Section("AudioProperties");
        ProfileSection soundManager = ProfileFile.Dacom.Section("SoundManager");

        bool useEax = audioProperties.GetBool("useEAX", false);

        ReverbSettings reverb = new((EaxEnvironment)audioProperties.GetUnsigned("reverbBaseEnvironment", (uint)EaxEnvironment.Generic),
            audioProperties.GetFloat("reverbMasterVolume", 0.0f), audioProperties.GetFloat("reverbDecayTime", 0.1f), audioProperties.GetFloat("reverbDamping", 1.0f));

        bool useHardware = !soundManager.GetBool("useNoHW", false);
        Log.Notice($"SoundMgr:2D HW{(soundManager.GetBool("use2DHW", useHardware) ? "" : " NOT")} requested and DISABLED with 0 HW buffers available.");
        Log.Notice($"SoundMgr:3D HW{(soundManager.GetBool("use3DHW", useHardware) ? "" : " NOT")} requested and DISABLED with 0 3D HW buffers available.");
        string algorithm = (soundManager.GetValue("3D_SW_Algorithm") ?? "LIGHT").ToUpperInvariant();
        string? algorithmName = algorithm switch
        {
            "FULL" => "Full Algorithm",
            "LIGHT" => "Light Algorithm",
            "BASIC" => "Basic Algorithm",
            "USER" => "User Default",
            _ => null,
        };
        if (algorithmName != null)
        {
            Log.Notice($"SoundMgr:Using {algorithmName} for DSound3D SW buffers.");
        }
        if (soundManager.GetBool("createAll2DInSoftware", false))
        {
            Log.Notice("SoundMgr:Forcing all 2D buffers to SW.");
        }

        bool rightHanded = soundManager.GetBool("rightHandedCoordinates", true);
        uint maxChannels = soundManager.GetUnsigned("maxSoundChannels", 0);

        bool neverSetStartPosition = soundManager.GetUnsigned("NEVER_SET_START_POS", 0) != 0;
        bool extraDebugInfo = soundManager.GetUnsigned("DISPLAY_EXTRA_DEBUG_INFO", 0) != 0;

        float maxPan = soundManager.GetUnsigned("max3DPan", 100);

        return new SoundManagerOptions
        {
            UseEax = useEax,
            RightHanded = rightHanded,
            ThreeDByDefault = algorithm != "NONE",
            MaxChannels = maxChannels,
            NeverSetStartPosition = neverSetStartPosition,
            ExtraDebugInfo = extraDebugInfo,
            MaxPan = maxPan,
            Reverb = reverb,
        };
    }
}
