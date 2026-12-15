using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Liberty.Client.Audio;

namespace Liberty.Client.Common;

public static class Sound
{
    public class Source : global::Liberty.Client.Audio.ISoundSource
    {
        public virtual bool Is3D()
        {
            return false;
        }

        public virtual bool GetPosition(out Vector position)
        {
            position = default;
            return false;
        }

        public virtual bool GetConeAngles(out uint inside, out uint outside)
        {
            inside = default;
            outside = default;
            return false;
        }

        public virtual bool GetConeOrientation(out Vector orientation)
        {
            orientation = default;
            return false;
        }

        public virtual bool GetConeOutsideAttenuation(out float attenuation)
        {
            attenuation = default;
            return false;
        }

        public virtual bool GetVelocity(out Vector velocity)
        {
            velocity = default;
            return false;
        }

        public virtual bool GetReverbMix(out float mix)
        {
            mix = default;
            return false;
        }

        public virtual bool GetHeadRelative(out bool headRelative)
        {
            headRelative = default;
            return false;
        }

        public virtual bool Preload(ArchetypeClient.SoundArchetype? sound)
        {
            return false;
        }

        public virtual bool IsPaused()
        {
            return PauseTime != 0;
        }

        public virtual void SetLoop(bool loop)
        {
            Looping = loop;
        }

        public virtual void SetPosition(in Vector position)
        {
        }

        public virtual void SetVelocity(in Vector velocity)
        {
        }

        public virtual void Attach(int instance, in Transform offset)
        {
        }

        public virtual int GetInstance()
        {
            return global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        }

        public virtual bool IsFadedOut()
        {
            return false;
        }

        public float GetPriority()
        {
            return Priority;
        }

        public SoundClass Type;
        public uint PauseTime;
        public bool Looping;
        public bool Inside;
        public bool Managed;
        public bool Started;
        public bool Timed;
        public float Pitch;
        public uint StartTime;
        public ArchetypeClient.SoundArchetype? SoundArchetype;
        public ArchetypeClient.SoundArchetype RequiredSoundArchetype => SoundArchetype ?? throw new InvalidOperationException("The sound source has no sound.");
        public float Volume;
        public float Pan;
        public uint ReferenceCount;
        public float Priority;
        public LinkedListNode<Sound.Source>? Node;

        public Source(bool managed)
        {
            Type = SoundClass.Effect;
            PauseTime = 0;
            Looping = false;
            Inside = false;
            this.Managed = managed;
            Started = false;
            Timed = false;
            Pitch = 0.0f;
            StartTime = 0;
            SoundArchetype = null;
            Volume = 0.0f;
            Pan = 0.0f;
            ReferenceCount = 1;
            Priority = MaxPriority;
            s_sourceCount++;
        }

        protected virtual void Destruct()
        {
            RemoveSource(this);
            s_sourceCount--;
        }

        public void Delete() => Destruct();

        public virtual void AddRef()
        {
            ++ReferenceCount;
        }

        public virtual void Release()
        {
            uint count = --ReferenceCount;
            if (count == 0)
            {
                Delete();
            }
        }

        public virtual void Start()
        {
            if (Started)
            {
                return;
            }

            if (Managed && !Timed)
            {
                uint time = ClientSoundManager.Current.GetCurrentTimeMilliseconds();
                if (StartTime != 0)
                {
                    time -= StartTime;
                }

                StartTime = time;
                Timed = true;
            }

            Started = true;
        }

        public virtual uint GetStartTime()
        {
            if (!Timed)
            {
                Start();
            }

            return StartTime;
        }

        [MemberNotNullWhen(true, nameof(Node))]
        public virtual bool IsOn()
        {
            return Node != null;
        }

        public virtual bool IsLooping()
        {
            return Looping;
        }

        public virtual int GetArchetype()
        {
            return RequiredSoundArchetype.GetHandle();
        }

        public virtual bool GetAttenuation(out float attenuation)
        {
            if (SoundArchetype == null)
            {
                attenuation = 0.0f;
                return false;
            }

            float total = ClassAttenuation(this) + (SoundArchetype.GetAttenuation() + Volume);
            if (total > 0.0f)
            {
                total = 0.0f;
            }
            else if (total < Silence)
            {
                total = Silence;
            }

            attenuation = total;
            return true;
        }

        public virtual bool GetFrequency(out float frequency)
        {
            if (SoundArchetype != null && SoundArchetype.IsPitchBendable() && Pitch != 0.0f)
            {
                frequency = Pitch;
                return true;
            }

            frequency = 0.0f;
            return false;
        }

        public virtual bool GetPan(out int pan)
        {
            pan = FloatToInt(this.Pan);
            return true;
        }

        public virtual bool GetMinDistance(out float distance)
        {
            if (SoundArchetype == null)
            {
                distance = default;
                return false;
            }

            distance = SoundArchetype.GetMinDistance();
            return true;
        }

        public virtual bool GetMaxDistance(out float distance)
        {
            if (SoundArchetype == null)
            {
                distance = default;
                return false;
            }

            float scale = PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.SoundMaxDistanceScale);
            distance = SoundArchetype.GetMaxDistance() * scale;
            return true;
        }

        public virtual bool PlayFrom([NotNullWhen(true)] ArchetypeClient.SoundArchetype? sound, int offset)
        {
            if (sound == null)
            {
                return false;
            }

            if (IsOn())
            {
                if (sound.Nickname.Id == RequiredSoundArchetype.Nickname.Id)
                {
                    SetOffset(offset);
                    return true;
                }

                Stop();
                GameLog.Warning($"attempted to re-play active sound ({sound.GetFile()})");
            }

            SoundArchetype = sound.GetLodSound();
            if (SoundArchetype == null)
            {
                return false;
            }

            Type = SoundArchetype.GetSoundType();
            StartTime = (uint)offset;
            Started = false;
            Timed = false;
            if (!Managed)
            {
                AddSource(this);
                return true;
            }

            if (!ClientSoundManager.IsAvailable || !SoundArchetype.AddRef())
            {
                return false;
            }

            AddSource(this);
            return true;
        }

        public virtual void Stop()
        {
            RemoveSource(this);
        }

        public virtual void SetOffset(int offset)
        {
            if (Timed)
            {
                StartTime = ClientSoundManager.Current.GetCurrentTimeMilliseconds() - (uint)offset;
            }
            else
            {
                StartTime = (uint)offset;
            }
        }

        public virtual void Pause()
        {
            if (ClientSoundManager.IsAvailable)
            {
                PauseTime = ClientSoundManager.Current.GetCurrentTimeMilliseconds();
                ClientSoundManager.Current.PauseSound(this);
            }
        }

        public virtual void Resume()
        {
            if (ClientSoundManager.IsAvailable)
            {
                if (Timed)
                {
                    StartTime += ClientSoundManager.Current.GetCurrentTimeMilliseconds() - PauseTime;
                }

                ClientSoundManager.Current.ResumeSound(this);
                PauseTime = 0;
            }
        }

        public virtual bool IsFinished()
        {
            if (Looping)
            {
                return false;
            }

            return HasEnded(this);
        }

        public virtual int GetLength()
        {
            uint length = 0;
            if (SoundArchetype == null)
            {
                return (int)length;
            }

            int handle = SoundArchetype.GetHandle();
            if (handle == -1)
            {
                return (int)length;
            }

            global::Liberty.Audio.SoundArchetype? archetype = ClientSoundManager.Current.GetArchetype(handle);
            if (archetype != null)
            {
                length = archetype.DurationMilliseconds;
                float frequency;
                if (GetFrequency(out frequency))
                {
                    if (frequency < -MaxPitch)
                    {
                        frequency = -MaxPitch;
                    }
                    else if (frequency > MaxPitch)
                    {
                        frequency = MaxPitch;
                    }

                    double scale = global::System.Math.Pow(2.0, frequency * 0.01f);
                    length = (uint)DoubleToLong(length / scale);
                }
            }

            return (int)length;
        }

        public virtual void UpdatePriority(in Vector ear)
        {
            float total;
            if (GetAttenuation(out total) && total <= Silence)
            {
                Priority = MaxPriority;
                return;
            }

            if (!Is3D())
            {
                Priority = Volume <= Silence ? MaxPriority : FlatPriority;
                return;
            }

            Vector position;
            GetPosition(out position);
            float distanceSquared = (ear - position).MagnitudeSquared();

            float maxDistance;
            if (GetMaxDistance(out maxDistance) && maxDistance * maxDistance < distanceSquared)
            {
                Priority = MaxPriority;
                return;
            }

            float minDistance;
            float distance = !GetMinDistance(out minDistance) ? 1.0f : minDistance;
            Priority = (float)(10.0 * global::System.Math.Log10(distance * FastMath.InverseSquareRoot(distanceSquared)));
        }

        public virtual void SetVolume(float volume)
        {
            if (volume < Silence)
            {
                this.Volume = Silence;
            }
            else if (volume > 0.0)
            {
                this.Volume = 0.0f;
            }
            else
            {
                this.Volume = volume;
            }
        }

        public virtual void SetPan(float pan)
        {
            if (pan < -MaxPan)
            {
                this.Pan = -MaxPan;
            }
            else if (pan > MaxPan)
            {
                this.Pan = MaxPan;
            }
            else
            {
                this.Pan = pan;
            }
        }

        public virtual void SetPitch(float pitch)
        {
            if (pitch > MaxPitch)
            {
                this.Pitch = MaxPitch;
            }
            else if (pitch < -MaxPitch)
            {
                this.Pitch = -MaxPitch;
            }
            else
            {
                this.Pitch = pitch;
            }
        }

        public virtual bool UpdateFrame(in Vector ear, float seconds)
        {
            UpdatePriority(ear);
            return !IsFinished();
        }

        public float GetViewAttenuation(SoundViewMode view)
        {
            if (view == SoundViewMode.Cockpit)
            {
                if (!Inside)
                {
                    return s_cockpitAttenuation;
                }
            }
            else if (view == SoundViewMode.Outside)
            {
                if (Inside)
                {
                    return Inaudible;
                }
            }

            return 0.0f;
        }
    }

    public class Source3D : Sound.Source
    {
        public Source3D() : base(true)
        {
            Position = new Vector(0.0f, 0.0f, 0.0f);
            ConeOrientation = new Vector(0.0f, 0.0f, 1.0f);
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            ConeInner = 0.0f;
            ConeOuter = OpenConeAngle;
            ConeOutsideVolume = 0.0f;
            Instance = -1;
        }

        public override bool Is3D()
        {
            return true;
        }

        public override int GetInstance()
        {
            return Instance;
        }

        public bool HasCone()
        {
            return ConeInner > 0.0f || ConeOuter < OpenConeAngle;
        }

        public Vector Position;
        public Vector ConeOrientation;
        public Vector Velocity;
        public float ConeInner;
        public float ConeOuter;
        public float ConeOutsideVolume;
        public int Instance;

        public override void SetPosition(in Vector position)
        {
            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                this.Position = EngineHost.Engine.GetTransform(Instance).InverseRotateTranslate(position);
            }
            else
            {
                this.Position = position;
            }
        }

        public override bool GetPosition(out Vector position)
        {
            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                position = EngineHost.Engine.GetTransform(Instance).RotateTranslate(this.Position);
            }
            else
            {
                position = this.Position;
            }

            return true;
        }

        public override void SetVelocity(in Vector velocity)
        {
            this.Velocity = velocity;
        }

        public override bool GetVelocity(out Vector velocity)
        {
            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(Instance);
                if (@object != null)
                {
                    velocity = @object.GetVelocity();
                }
                else
                {
                    velocity = new Vector(0.0f, 0.0f, 0.0f);
                }
            }
            else
            {
                velocity = this.Velocity;
            }

            return true;
        }

        public override void Attach(int instance, in Transform offset)
        {
            this.Instance = instance;
            Position = offset.Translation;
        }

        public void SetConeAngles(float inner, float outer)
        {
            ConeInner = inner;
            ConeOuter = outer;
        }

        public override bool GetConeAngles(out uint inside, out uint outside)
        {
            if (!HasCone())
            {
                inside = default;
                outside = default;
                return false;
            }

            inside = (uint)FloatToLong(ConeInner);
            outside = (uint)FloatToLong(ConeOuter);
            return true;
        }

        public void SetConeOutsideVolume(float volume)
        {
            ConeOutsideVolume = volume;
        }

        public override bool GetConeOutsideAttenuation(out float attenuation)
        {
            if (!HasCone())
            {
                attenuation = default;
                return false;
            }

            attenuation = ConeOutsideVolume;
            return true;
        }

        public override bool GetConeOrientation(out Vector orientation)
        {
            if (!HasCone())
            {
                orientation = default;
                return false;
            }

            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                orientation = EngineHost.Engine.GetOrientation(Instance) * ConeOrientation;
            }
            else
            {
                orientation = ConeOrientation;
            }

            return true;
        }

        public override bool UpdateFrame(in Vector ear, float seconds)
        {
            if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                Position = Position + Velocity * seconds;
            }

            UpdatePriority(ear);
            return !IsFinished();
        }
    }

    public class StreamedSource : Sound.Source
    {
        public StreamedSource() : base(false)
        {
            Stream = 0;
            FadeTarget = 0.0f;
            FadeTimeLeft = -1.0f;
            StopWhenFaded = false;
        }

        public override void SetOffset(int offset)
        {
            GameLog.Error("Tried to restart streaming sound");
        }

        public void Fade(float level, float time)
        {
            FadeTarget = level;
            FadeTimeLeft = time;
        }

        public int Stream;
        public float FadeTarget;
        public float FadeTimeLeft;
        public bool StopWhenFaded;

        public override bool PlayFrom(ArchetypeClient.SoundArchetype? sound, int offset)
        {
            Preload(sound);
            StartStream(sound, offset);
            return IsOpen(Stream);
        }

        public override bool Preload(ArchetypeClient.SoundArchetype? sound)
        {
            if (ClientStreamer.Started)
            {
                sound = Require(sound);
                Stream = ClientStreamer.Open(sound.GetFile(), global::Liberty.Files.FileSystems.DataFolder.Files, play: false, loop: IsLooping());
                if (!IsOpen(Stream))
                {
                    GameLog.Warning($"Failed to start streamer sound {sound.GetFile()}");
                    return false;
                }
            }

            return true;
        }

        public override void Stop()
        {
            if (Stream != 0)
            {
                global::Liberty.Audio.Streamer.Stop(Stream);
                global::Liberty.Audio.Streamer.Close(Stream);
                Stream = 0;
            }

            FadeTarget = 0.0f;
            FadeTimeLeft = -1.0f;
            base.Stop();
        }

        public override void Pause()
        {
            if (this != s_music && ClientStreamer.Started && IsOpen(Stream))
            {
                PauseTime = 1;
                global::Liberty.Audio.Streamer.Stop(Stream);
            }
        }

        public override void Resume()
        {
            if (this != s_music && ClientStreamer.Started && IsOpen(Stream))
            {
                global::Liberty.Audio.Streamer.Restart(Stream);
                PauseTime = 0;
            }
        }

        public override bool IsFinished()
        {
            if (IsOpen(Stream) && !IsFadedOut())
            {
                global::Liberty.Audio.StreamStatus status = global::Liberty.Audio.Streamer.GetStatus(Stream);
                if (status != global::Liberty.Audio.StreamStatus.Completed && status != global::Liberty.Audio.StreamStatus.Invalid)
                {
                    return base.IsFinished();
                }
            }

            return true;
        }

        public override void SetVolume(float volume)
        {
            this.Volume = ClampVolume(volume);
            Fade(this.Volume, 0.0f);
            UpdateVolume();
        }

        public override void SetPan(float pan)
        {
            this.Pan = pan < -MaxPan ? -MaxPan : (pan > MaxPan ? MaxPan : pan);
            if (Stream != 0)
            {
                int streamPan = 0;
                GetPan(out streamPan);
                if (streamPan < -MaxPan)
                {
                    streamPan = -MaxPan;
                }
                else if (streamPan > MaxPan)
                {
                    streamPan = MaxPan;
                }

                global::Liberty.Audio.Streamer.SetPan(Stream, streamPan);
            }
        }

        public override void SetLoop(bool loop)
        {
            if (loop == IsLooping())
            {
                return;
            }

            if (IsOn() && loop)
            {
                GameLog.Error($"streamed source {RequiredSoundArchetype.GetFile()} attributes changing _after_ the stream was started");
            }

            Looping = loop;
        }

        public override bool IsFadedOut()
        {
            return StopWhenFaded && Volume <= FadeTarget;
        }

        public override bool UpdateFrame(in Vector ear, float seconds)
        {
            UpdatePriority(ear);
            if (IsFinished())
            {
                return false;
            }

            float level = Volume;
            if (FadeStep(level, FadeTarget, seconds, ref FadeTimeLeft, ref level))
            {
                Volume = ClampVolume(level);
            }

            UpdateVolume();
            return true;
        }

        public void StartStream(ArchetypeClient.SoundArchetype? sound, int offset)
        {
            if (ClientStreamer.Started && IsOpen(Stream) && base.PlayFrom(sound, offset))
            {
                UpdateVolume();
                global::Liberty.Audio.Streamer.Restart(Stream);
                if (global::Liberty.Audio.Streamer.GetStatus(Stream) == global::Liberty.Audio.StreamStatus.Invalid)
                {
                    GameLog.Warning($"Bad streamer status upon starting sound {sound.GetFile()}");
                }
            }
        }

        public void UpdateVolume()
        {
            if (Stream == 0 || SoundArchetype == null)
            {
                return;
            }

            float total = (ClassAttenuation(this) + SoundArchetype.GetAttenuation() + Volume) * HundredthsPerDecibel;
            int streamVolume;
            if (total < Silence * HundredthsPerDecibel)
            {
                streamVolume = SilentStreamVolume;
            }
            else if (total > 0.0f)
            {
                streamVolume = 0;
            }
            else
            {
                streamVolume = FloatToInt(total);
            }

            global::Liberty.Audio.Streamer.SetVolume(Stream, streamVolume);
        }
    }

    public static float DuckingCommDownBy = -6.0f;
    public static float DuckingCommDownTime = 0.25f;
    public static float DuckingCommUpTime = 0.25f;
    public static float SpaceflightDialoguePanRange = 90.0f;
    public static float SpaceflightDialoguePanFactor = 20.0f;

    public static bool FadeStep(float level, float target, float seconds, ref float timeLeft, ref float result)
    {
        if (timeLeft < 0.0f)
        {
            return false;
        }

        timeLeft -= seconds;
        if (timeLeft <= 0.0f)
        {
            timeLeft = -1.0f;
            result = target;
            return true;
        }

        float levelPower = global::System.MathF.Exp(level * 0.23025851f);
        float targetPower = global::System.MathF.Exp(target * 0.23025851f);
        float power = levelPower + (targetPower - levelPower) * (seconds / (timeLeft + seconds));
        if (power <= 2.51189e-10f)
        {
            result = Sound.Silence;
            return true;
        }

        result = (float)(10.0 * global::System.Math.Log10(power));
        return true;
    }

    public static void AddArchetypeReference(in IdString nickname)
    {
        if (!nickname.IsEmpty())
        {
            ArchetypeClient.SoundArchetype? sound = ArchetypeClient.IniSound.Find(nickname);
            if (sound != null)
            {
                sound.AddRef();
            }
        }
    }

    public static void ReleaseArchetype(in IdString nickname)
    {
        if (!nickname.IsEmpty())
        {
            ArchetypeClient.SoundArchetype? sound = ArchetypeClient.IniSound.Find(nickname);
            if (sound != null)
            {
                sound.Release();
            }
        }
    }

    public static void ReadConfig(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("CFG"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("COCKPIT_ATTENUATION"))
                {
                    Sound.s_cockpitAttenuation = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_rtc_down_by"))
                {
                    Sound.s_duckingRtcDownBy = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_rtc_down_time"))
                {
                    Sound.s_duckingRtcDownTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_spaceflight_down_by"))
                {
                    Sound.s_duckingSpaceflightDownBy = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_spaceflight_down_time"))
                {
                    Sound.s_duckingSpaceflightDownTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_spaceflight_up_time"))
                {
                    Sound.s_duckingSpaceflightUpTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_comm_down_by"))
                {
                    DuckingCommDownBy = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_comm_down_time"))
                {
                    DuckingCommDownTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ducking_comm_up_time"))
                {
                    DuckingCommUpTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("music_fade_time"))
                {
                    Sound.s_musicFadeTime = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("cross_fade_silence"))
                {
                    Sound.s_crossFadeSilence = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("spaceflight_dialogue_pan_range"))
                {
                    SpaceflightDialoguePanRange = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("spaceflight_dialogue_pan_factor"))
                {
                    SpaceflightDialoguePanFactor = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("ear_doppler_factor"))
                {
                    if (ClientSoundManager.IsAvailable)
                    {
                        ClientSoundManager.Current.SetEarDopplerFactor(ini.GetValueFloat(0));
                    }
                }
                else if (ini.IsValue("ear_rolloff_factor"))
                {
                    if (ClientSoundManager.IsAvailable)
                    {
                        ClientSoundManager.Current.SetEarRolloffFactor(ini.GetValueFloat(0));
                    }
                }
            }
        }
    }

    public static int CountPlaying(ArchetypeClient.SoundArchetype? sound)
    {
        int count = 0;
        foreach (Sound.Source source in Sound.s_sounds)
        {
            if (source.SoundArchetype == sound)
            {
                count++;
            }
        }

        return count;
    }

    public static void SetViewMode(SoundViewMode mode)
    {
        Sound.s_viewMode = mode;
    }

    internal static Vector s_ear = new(0.0f, 0.0f, 0.0f);

    public static void UpdateAll(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds)
    {
        Sound.s_activeSounds.Clear();
        FadeStep(Sound.s_duckLevel, Sound.s_duckTarget, seconds, ref Sound.s_duckTimeLeft, ref Sound.s_duckLevel);

        if (camera != null)
        {
            s_ear = camera.Position;
            if (ClientSoundManager.IsAvailable)
            {
                ClientSoundManager.Current.SetEarOrientation(camera.Orientation);
                ClientSoundManager.Current.SetEarPosition(s_ear);
                EngineCamera? current = (EngineCamera?)EngineCamera.GetCurrent();
                if (current != null)
                {
                    Vector velocity = current.GetVelocity();
                    ClientSoundManager.Current.SetEarVelocity(velocity);
                }
            }
        }
        else if (ClientSoundManager.IsAvailable)
        {
            s_ear = ClientSoundManager.Current.GetEarPosition();
        }

        int maxSounds = (int)Sound.MaxActiveSounds;
        if (ClientConfig.IsOptionOn(ConfigOption.Audio))
        {
            int count = PerformanceOptions.GetMaxSubmittedSounds();
            maxSounds = (int)(count < (int)Sound.MaxActiveSounds ? (uint)count : Sound.MaxActiveSounds);
            if (maxSounds < Sound.MinActiveSounds)
            {
                maxSounds = Sound.MinActiveSounds;
            }
        }

        for (LinkedListNode<Sound.Source>? node = Sound.s_sounds.Last; node != null; )
        {
            Sound.Source source = node.Value;
            node = node.Previous;
            if (!source.IsPaused() && source.UpdateFrame(s_ear, seconds) && source.Managed)
            {
                if (source.Priority != Sound.MaxPriority && Sound.s_activeSounds.Count < Sound.MaxActiveSounds)
                {
                    Sound.s_activeSounds.Add(source);
                }
                else if (!source.Started)
                {
                    source.Start();
                }
            }
        }

        if (ClientSoundManager.IsAvailable)
        {
            ListSort.SortAsVisualCpp(CollectionsMarshal.AsSpan(Sound.s_activeSounds), (first, second) => first.GetPriority() > second.GetPriority());

            if (Sound.s_activeSounds.Count > maxSounds)
            {
                Sound.s_activeSounds.RemoveRange(maxSounds, Sound.s_activeSounds.Count - maxSounds);
            }

            ISoundSource?[] active = new ISoundSource?[Sound.MaxActiveSounds];
            for (int activeIndex = 0; activeIndex < Sound.s_activeSounds.Count; activeIndex++)
            {
                if (!Sound.s_activeSounds[activeIndex].Started)
                {
                    Sound.s_activeSounds[activeIndex].Start();
                }

                active[activeIndex] = Sound.s_activeSounds[activeIndex];
            }

            ClientSoundManager.Current.SetActiveSounds(active, (uint)Sound.s_activeSounds.Count);
            ClientSoundManager.Current.Update();
        }

        for (LinkedListNode<Sound.Source>? node = Sound.s_sounds.First; node != null; )
        {
            Sound.Source source = node.Value;
            node = node.Next;
            if (!source.IsPaused() && source.IsFinished())
            {
                source.Stop();
            }
        }
    }

    public static void StopAllBut(ArchetypeClient.SoundArchetype? sound)
    {
        if (Sound.s_music != null)
        {
            Sound.s_music.Stop();
            Sound.s_music.Release();
            Sound.s_music = null;
        }

        if (Sound.s_ambience != null)
        {
            Sound.s_ambience.Stop();
            Sound.s_ambience.Release();
            Sound.s_ambience = null;
        }

        for (LinkedListNode<Sound.Source>? node = Sound.s_sounds.First; node != null; )
        {
            Sound.Source source = node.Value;
            node = node.Next;
            if (sound != source.SoundArchetype)
            {
                source.Stop();
            }
        }

        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.Update();
        }

        Sound.s_duckTarget = 0.0f;
        Sound.s_duckLevel = 0.0f;
        Sound.s_duckCount = 0;
        Sound.s_duckTimeLeft = -1.0f;
    }

    public static void Shutdown()
    {
        StopAllBut(null);
        if (Sound.s_sourceCount != 0)
        {
            GameLog.Warning($"sound reference count leaks detected: {Sound.s_sourceCount} sounds");
        }
    }

    public static void PauseAll()
    {
        foreach (Sound.Source source in Sound.s_sounds)
        {
            source.Pause();
        }
    }

    public static void ResumeAll()
    {
        foreach (Sound.Source source in Sound.s_sounds)
        {
            if (source.IsPaused())
            {
                source.Resume();
            }
        }
    }

    public static void StopAll(ArchetypeClient.SoundArchetype? sound)
    {
        for (LinkedListNode<Sound.Source>? node = Sound.s_sounds.First; node != null; )
        {
            Sound.Source source = node.Value;
            node = node.Next;
            if (source.SoundArchetype == sound)
            {
                source.Stop();
            }
        }
    }

    public static void PlayOnce(ArchetypeClient.SoundArchetype? sound, PlayOptions? options, ref Sound.Source? instance)
    {
        if (CountPlaying(sound) != 0)
        {
            return;
        }

        Play(sound, options, ref instance, false);
    }

    public static void PlayOnce(ArchetypeClient.SoundArchetype? sound, PlayOptions? options)
    {
        if (CountPlaying(sound) != 0)
        {
            return;
        }

        Play(sound, options, false);
    }

    public static void PlayOrRestart(ArchetypeClient.SoundArchetype? sound, PlayOptions? options)
    {
        foreach (Sound.Source source in Sound.s_sounds)
        {
            if (source.SoundArchetype == sound)
            {
                source.SetOffset(0);
                return;
            }
        }

        Play(sound, options, false);
    }

    public static bool Play(ArchetypeClient.SoundArchetype? sound, PlayOptions? options, [NotNullWhen(true)] ref Sound.Source? instance, bool preload)
    {
        Sound.Source? source = StartSource(sound, options, preload);
        if (source == null)
        {
            return false;
        }

        instance = source;
        return true;
    }

    public static bool Play(ArchetypeClient.SoundArchetype? sound, PlayOptions? options, bool preload)
    {
        Sound.Source? source = StartSource(sound, options, preload);
        source?.Release();
        return source != null;
    }

    private static Sound.Source? StartSource(ArchetypeClient.SoundArchetype? sound, PlayOptions? options, bool preload)
    {
        if (sound == null)
        {
            return null;
        }

        Sound.Source source;
        if (!sound.IsStreamed() && !(options != null && options.Streamed))
        {
            if (options != null && options.Is3d)
            {
                source = new Sound.Source3D();
            }
            else
            {
                source = new Sound.Source(true);
            }
        }
        else
        {
            source = new Sound.StreamedSource();
        }

        if (options != null)
        {
            source.Inside = options.Inside;
            source.Looping = options.Loop;
            source.Volume = options.VolumeDecibels;
            source.SetPosition(options.Position);
        }

        source.Pitch = sound.GetPitch();

        int offset = options != null ? options.OffsetMilliseconds : 0;
        bool played;
        if (!preload)
        {
            played = source.PlayFrom(sound, offset);
        }
        else
        {
            played = source.Preload(sound);
        }

        if (!played)
        {
            source.Release();
            return null;
        }

        return source;
    }

    public static void PlayMusic(in IdString nickname, bool loop, float fadeTime)
    {
        Sound.CrossFade(ref Sound.s_music, SoundClass.Music, nickname, loop, fadeTime);
    }

    public static void PlayAmbience(in IdString nickname, bool loop, float fadeTime)
    {
        Sound.CrossFade(ref Sound.s_ambience, SoundClass.Ambience, nickname, loop, fadeTime);
    }

    public static bool GetMusic([NotNullWhen(true)] ref Sound.Source? instance)
    {
        if (Sound.s_music == null)
        {
            return false;
        }

        instance = Sound.s_music;
        Sound.s_music.AddRef();
        return true;
    }

    public static void GetAmbience(ref Sound.Source? instance)
    {
        if (Sound.s_ambience == null)
        {
            return;
        }

        instance = Sound.s_ambience;
        Sound.s_ambience.AddRef();
    }

    public static void GetDuckingDefaults(out float level, out float fadeTime, out float musicFadeTime)
    {
        bool cutScene = Sound.s_viewMode == SoundViewMode.CutScene;
        level = cutScene ? Sound.s_duckingRtcDownBy : Sound.s_duckingSpaceflightDownBy;
        fadeTime = cutScene ? Sound.s_duckingRtcDownTime : Sound.s_duckingSpaceflightDownTime;
        musicFadeTime = Sound.s_musicFadeTime;
    }

    public static void FadeMusic(float level, float time)
    {
        Sound.FadeStream(Sound.s_music, level, time);
    }

    public static void FadeAmbience(float level, float time)
    {
        Sound.FadeStream(Sound.s_ambience, level, time);
    }

    public static void DuckBegin()
    {
        if (Sound.s_duckCount == 0)
        {
            Sound.s_duckTimeLeft = Sound.s_duckingSpaceflightDownTime;
            Sound.s_duckTarget = Sound.s_duckingSpaceflightDownBy;
        }

        Sound.s_duckCount++;
    }

    public static void DuckEnd()
    {
        if (--Sound.s_duckCount == 0)
        {
            Sound.s_duckTarget = 0.0f;
            Sound.s_duckTimeLeft = Sound.s_duckingSpaceflightUpTime;
        }
    }

    public static void SetMusicVolume(float volume)
    {
        Sound.s_musicVolume = Sound.VolumeToLevel(volume);
    }

    public static void SetAmbienceVolume(float volume)
    {
        Sound.s_ambienceVolume = Sound.VolumeToLevel(volume);
    }

    public static void SetEffectsVolume(float volume)
    {
        Sound.s_effectsVolume = Sound.VolumeToLevel(volume);
    }

    public static void SetInterfaceVolume(float volume)
    {
        Sound.s_interfaceVolume = Sound.VolumeToLevel(volume);
    }

    public static void SetVoiceVolume(float volume)
    {
        Sound.s_voiceVolume = Sound.VolumeToLevel(volume);
    }

    public static void WriteConfigCensus(CensusWriter census)
    {
        census.Section("client.sound_config");
        using CensusScope scope = new(census, "sound_config");
        census.Real("cockpit_attenuation", Sound.s_cockpitAttenuation);
        census.Real("ducking_rtc_down_by", Sound.s_duckingRtcDownBy);
        census.Real("ducking_rtc_down_time", Sound.s_duckingRtcDownTime);
        census.Real("ducking_spaceflight_down_by", Sound.s_duckingSpaceflightDownBy);
        census.Real("ducking_spaceflight_down_time", Sound.s_duckingSpaceflightDownTime);
        census.Real("ducking_spaceflight_up_time", Sound.s_duckingSpaceflightUpTime);
        census.Real("ducking_comm_down_by", DuckingCommDownBy);
        census.Real("ducking_comm_down_time", DuckingCommDownTime);
        census.Real("ducking_comm_up_time", DuckingCommUpTime);
        census.Real("music_fade_time", Sound.s_musicFadeTime);
        census.Real("cross_fade_silence", Sound.s_crossFadeSilence);
        census.Real("spaceflight_dialogue_pan_range", SpaceflightDialoguePanRange);
        census.Real("spaceflight_dialogue_pan_factor", SpaceflightDialoguePanFactor);
    }

    internal const float Silence = -96.0f;
    internal const float HundredthsPerDecibel = 100.0f;
    internal const int SilentStreamVolume = -9999;
    internal const int MaxPan = 10000;
    internal const int MaxPitch = 100;
    internal const int OpenConeAngle = 360;
    internal const float Inaudible = -1e10f;
    internal const uint MaxActiveSounds = 128;
    internal const int MinActiveSounds = 8;
    internal const float DefaultFade = 1e8f;
    internal const float MaxPriority = 3.4028234663852886e+38f;
    internal const float FlatPriority = 100.0f;
    internal static float s_musicFadeTime = 3.0f;
    internal static float s_crossFadeSilence = Silence;
    internal static float s_duckingRtcDownBy = -10.0f;
    internal static float s_duckingRtcDownTime = 0.25f;
    internal static float s_duckingSpaceflightDownBy = -6.0f;
    internal static float s_duckingSpaceflightDownTime = 0.2f;
    internal static float s_duckingSpaceflightUpTime = 0.75f;
    internal static float s_cockpitAttenuation = 0.0f;
    internal static float s_duckTimeLeft = -1.0f;
    internal static float s_duckTarget = 0.0f;
    internal static float s_duckLevel = 0.0f;
    internal static int s_duckCount = 0;
    internal static SoundViewMode s_viewMode = SoundViewMode.None;
    internal static Sound.StreamedSource? s_music;
    internal static Sound.StreamedSource? s_ambience;
    internal static int s_sourceCount = 0;
    internal static float s_musicVolume;
    internal static float s_ambienceVolume;
    internal static float s_effectsVolume;
    internal static float s_interfaceVolume;
    internal static float s_voiceVolume;
    internal static LinkedList<Sound.Source> s_sounds = [];
    internal static List<Sound.Source> s_activeSounds = new((int)MaxActiveSounds);

    internal static float VolumeToLevel(float volume)
    {
        float level = Silence;
        if (volume > 0.0012886f)
        {
            level = global::System.MathF.Log(volume) * 14.42695f;
        }

        return level;
    }

    internal static float ClampVolume(float volume)
    {
        return volume < Silence ? Silence : (volume > 0.0 ? 0.0f : volume);
    }

    internal static float ClassAttenuation(Sound.Source source)
    {
        float view = 0.0f;
        float level = 0.0f;
        switch (source.Type)
        {
            case SoundClass.Effect:
                view = source.GetViewAttenuation(s_viewMode);
                level = s_duckLevel + s_effectsVolume;
                break;

            case SoundClass.DuckedVoice:
                level = s_voiceVolume + s_duckLevel;
                break;

            case SoundClass.Interface:
                if (s_viewMode == SoundViewMode.Outside)
                {
                    view = Inaudible;
                }
                else
                {
                    level = s_interfaceVolume;
                }
                break;

            case SoundClass.Voice:
                level = s_voiceVolume;
                break;

            case SoundClass.Music:
                level = s_musicVolume + s_duckLevel;
                break;

            case SoundClass.Ambience:
                view = source.GetViewAttenuation(s_viewMode);
                level = s_ambienceVolume + s_duckLevel;
                break;
        }

        return level + view;
    }

    internal static void RemoveSource(Sound.Source source)
    {
        if (!source.IsOn())
        {
            return;
        }

        if (source.Managed)
        {
            source.RequiredSoundArchetype.Release();
            ClientSoundManager.Current.RemoveActiveSound(source);
        }

        s_sounds.Remove(source.Node);
        source.Node = null;
        source.Release();
    }

    internal static void AddSource(Sound.Source source)
    {
        source.AddRef();
        source.Node = s_sounds.AddLast(source);
    }

    internal static void CrossFade(ref Sound.StreamedSource? stream, SoundClass type, in IdString nickname, bool loop, float fadeTime)
    {
        float silence = s_crossFadeSilence;
        float time = s_musicFadeTime;
        if (fadeTime >= 0.0)
        {
            time = fadeTime;
        }

        if (stream != null)
        {
            if (!nickname.IsEmpty() && stream.SoundArchetype == ArchetypeClient.IniSound.Find(nickname))
            {
                return;
            }

            stream.Fade(silence, time);
            stream.StopWhenFaded = true;
            stream.Release();
            stream = null;
        }

        if (nickname.IsEmpty())
        {
            return;
        }

        PlayOptions options = new();
        options.Loop = loop;
        options.Streamed = true;
        options.VolumeDecibels = silence;
        Sound.Source? source = null;
        if (!Sound.Play(ArchetypeClient.IniSound.Find(nickname), options, ref source, false))
        {
            return;
        }

        stream = (Sound.StreamedSource)source;
        stream.Type = type;
        stream.Fade(0.0f, time);
    }

    internal static void FadeStream(Sound.StreamedSource? source, float level, float time)
    {
        if (source == null)
        {
            return;
        }

        if (level > DefaultFade)
        {
            level = s_viewMode == SoundViewMode.CutScene ? s_duckingRtcDownBy : s_duckingSpaceflightDownBy;
        }

        if (time > DefaultFade)
        {
            time = s_viewMode == SoundViewMode.CutScene ? s_duckingRtcDownTime : s_duckingSpaceflightDownTime;
        }

        source.Fade(level, time);
    }

    internal static bool HasEnded(Sound.Source source)
    {
        if (source.SoundArchetype == null || (!ClientSoundManager.IsAvailable && source.Managed))
        {
            return true;
        }

        if (!source.Started || !source.Managed)
        {
            return false;
        }

        if (source.SoundArchetype.GetHandle() == -1)
        {
            return true;
        }

        uint now = ClientSoundManager.Current.GetCurrentTimeMilliseconds();
        uint length = (uint)source.GetLength();
        return source.StartTime + length < now;
    }

    internal static bool IsOpen(int stream)
    {
        return stream != 0 && stream != -1;
    }
}
