
namespace Liberty.Client;
using static Liberty.Client.Sound_cpp;

public static partial class Sound
{
    public partial class Source
    {

        public Source(int managed)
        {
            type = 0;
            paused = 0;
            looping = 0;
            inside = 0;
            this.managed = (byte)(managed != 0 ? 1 : 0);
            started = 0;
            timed = 0;
            pitch = 0.0f;
            start_time = 0;
            arch = null;
            volume = 0.0f;
            pan = 0.0f;
            refs = 1;
            priority = maxPriority;
            sourceCount++;
        }

        protected virtual void Destruct()
        {
            RemoveSource(this);
            sourceCount--;
        }

        public void Delete() => Destruct();

        public virtual int AddRef()
        {
            return (int)++refs;
        }

        public virtual int Release()
        {
            uint count = --refs;
            if (count == 0)
            {
                Delete();
            }

            return (int)count;
        }

        public virtual void Start()
        {
            if (started != 0)
            {
                return;
            }

            if (managed != 0 && timed == 0)
            {
                uint time = ClientDALib.Sound!.GetCurrentTimeMs();
                if (start_time != 0)
                {
                    time -= start_time;
                }

                start_time = time;
                timed = 1;
            }

            started = 1;
        }

        public virtual uint GetStartTime()
        {
            if (timed == 0)
            {
                Start();
            }

            return start_time;
        }

        public virtual bool IsOn()
        {
            return node.HasValue;
        }

        public virtual bool IsLooping()
        {
            return looping != 0;
        }

        public virtual int GetArchetype()
        {
            return arch!.get_handle();
        }

        public virtual bool GetAttenuation(out float attenuation)
        {
            if (arch == null)
            {
                attenuation = 0.0f;
                return false;
            }

            float total = ClassAttenuation(this) + (arch.get_attenuation() + volume);
            if (total > 0.0f)
            {
                total = 0.0f;
            }
            else if (total < SILENCE)
            {
                total = SILENCE;
            }

            attenuation = total;
            return true;
        }

        public virtual bool GetFrequency(out float frequency)
        {
            if (arch != null && arch.is_pitch_bendable() && pitch != 0.0f)
            {
                frequency = pitch;
                return true;
            }

            frequency = 0.0f;
            return false;
        }

        public virtual bool GetPan(out int pan)
        {
            pan = FloatToInt(this.pan);
            return true;
        }

        public virtual bool GetMinDistance(out float distance)
        {
            if (arch == null)
            {
                distance = default;
                return false;
            }

            distance = arch.get_min_distance();
            return true;
        }

        public virtual bool GetMaxDistance(out float distance)
        {
            if (arch == null)
            {
                distance = default;
                return false;
            }

            float scale = PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.SOUND_MAX_DIST_SCALE);
            distance = arch.get_max_distance() * scale;
            return true;
        }

        public virtual bool play(Archetype_Client.ISound? sound, int offset)
        {
            if (sound == null)
            {
                return false;
            }

            if (IsOn())
            {
                if (sound.nickname.id == arch!.nickname.id)
                {
                    set_offset(offset);
                    return true;
                }

                stop();
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: attempted to re-play active sound (%s)", "Lancer/cmn/Sound.cpp", 1037, sound.get_file());
            }

            arch = sound.get_lod_sound();
            if (arch == null)
            {
                return false;
            }

            type = arch.get_type();
            start_time = (uint)offset;
            started = 0;
            timed = 0;
            if (managed == 0)
            {
                AddSource(this);
                return true;
            }

            if (ClientDALib.Sound == null || !arch.AddRef())
            {
                return false;
            }

            AddSource(this);
            return true;
        }

        public virtual void stop()
        {
            RemoveSource(this);
        }

        public virtual void set_offset(int offset)
        {
            if (timed != 0)
            {
                start_time = ClientDALib.Sound!.GetCurrentTimeMs() - (uint)offset;
            }
            else
            {
                start_time = (uint)offset;
            }
        }

        public virtual void pause()
        {
            if (ClientDALib.Sound != null)
            {
                paused = ClientDALib.Sound.GetCurrentTimeMs();
                ClientDALib.Sound.PauseSound(this);
            }
        }

        public virtual void resume()
        {
            if (ClientDALib.Sound != null)
            {
                if (timed != 0)
                {
                    start_time += ClientDALib.Sound.GetCurrentTimeMs() - paused;
                }

                ClientDALib.Sound.ResumeSound(this);
                paused = 0;
            }
        }

        public virtual bool is_finished()
        {
            if (looping != 0)
            {
                return false;
            }

            return HasEnded(this);
        }

        public virtual int get_length()
        {
            uint length = 0;
            if (arch == null)
            {
                return (int)length;
            }

            int handle = arch.get_handle();
            if (handle == -1)
            {
                return (int)length;
            }

            global::Liberty.Audio.SoundArchetype? archetype = ClientDALib.Sound!.GetArchetype(handle);
            if (archetype != null)
            {
                length = archetype.DurationMs;
                float frequency;
                if (GetFrequency(out frequency))
                {
                    if (frequency < -100.0f)
                    {
                        frequency = -100.0f;
                    }
                    else if (frequency > 100.0f)
                    {
                        frequency = 100.0f;
                    }

                    double scale = global::System.Math.Pow(2.0, frequency * 0.01f);
                    length = (uint)DoubleToLong(length / scale);
                }
            }

            return (int)length;
        }

        public virtual void update_priority(in Vector ear)
        {
            float total;
            if (GetAttenuation(out total) && total <= SILENCE)
            {
                priority = maxPriority;
                return;
            }

            if (!Is3D())
            {
                priority = volume <= SILENCE ? maxPriority : flatPriority;
                return;
            }

            Vector position;
            GetPosition(out position);
            float distance2 = (ear - position).MagnitudeSquared();

            float max_distance;
            if (GetMaxDistance(out max_distance) && max_distance * max_distance < distance2)
            {
                priority = maxPriority;
                return;
            }

            float min_distance;
            float distance = !GetMinDistance(out min_distance) ? 1.0f : min_distance;
            priority = (float)(10.0 * global::System.Math.Log10(distance * fast_inv_sqrt(distance2)));
        }

        public virtual void set_volume(float volume)
        {
            if (volume < -96.0)
            {
                this.volume = SILENCE;
            }
            else if (volume > 0.0)
            {
                this.volume = 0.0f;
            }
            else
            {
                this.volume = volume;
            }
        }

        public virtual void set_pan(float pan)
        {
            if (pan < -10000.0f)
            {
                this.pan = -10000.0f;
            }
            else if (pan > 10000.0f)
            {
                this.pan = 10000.0f;
            }
            else
            {
                this.pan = pan;
            }
        }

        public virtual void set_pitch(float pitch)
        {
            if (pitch > 100.0f)
            {
                this.pitch = 100.0f;
            }
            else if (pitch < -100.0f)
            {
                this.pitch = -100.0f;
            }
            else
            {
                this.pitch = pitch;
            }
        }

        public virtual bool update(in Vector ear, float dt)
        {
            update_priority(ear);
            return !is_finished();
        }

        public float get_view_attenuation(int view)
        {
            if (view == VIEW_COCKPIT)
            {
                if (inside == 0)
                {
                    return cockpitAttenuation;
                }
            }
            else if (view == VIEW_OUTSIDE)
            {
                if (inside != 0)
                {
                    return INAUDIBLE;
                }
            }

            return 0.0f;
        }
    }
}

public static partial class Sound
{
    public partial class Source3D
    {

        public override void set_position(in Vector position)
        {
            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                this.position = DALib.Engine.GetTransform(instance).InverseRotateTranslate(position);
            }
            else
            {
                this.position = position;
            }
        }

        public override bool GetPosition(out Vector position)
        {
            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                position = DALib.Engine.GetTransform(instance).RotateTranslate(this.position);
            }
            else
            {
                position = this.position;
            }

            return true;
        }

        public override void set_velocity(in Vector velocity)
        {
            this.velocity = velocity;
        }

        public override bool GetVelocity(out Vector velocity)
        {
            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
                if (@object != null)
                {
                    velocity = @object.get_velocity();
                }
                else
                {
                    velocity = new Vector(0.0f, 0.0f, 0.0f);
                }
            }
            else
            {
                velocity = this.velocity;
            }

            return true;
        }

        public override void attach(int instance, in Transform offset)
        {
            this.instance = instance;
            position = offset.Translation;
        }

        public void set_cone_angles(float inner, float outer)
        {
            cone_inner = inner;
            cone_outer = outer;
        }

        public override bool GetConeAngles(out uint inside, out uint outside)
        {
            if (!has_cone())
            {
                inside = default;
                outside = default;
                return false;
            }

            inside = (uint)FloatToLong(cone_inner);
            outside = (uint)FloatToLong(cone_outer);
            return true;
        }

        public void set_cone_outside_volume(float volume)
        {
            cone_outside_volume = volume;
        }

        public override bool GetConeOutsideAttenuation(out float attenuation)
        {
            if (!has_cone())
            {
                attenuation = default;
                return false;
            }

            attenuation = cone_outside_volume;
            return true;
        }

        public override bool GetConeOrientation(out Vector orientation)
        {
            if (!has_cone())
            {
                orientation = default;
                return false;
            }

            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                orientation = DALib.Engine.GetOrientation(instance) * cone_orientation;
            }
            else
            {
                orientation = cone_orientation;
            }

            return true;
        }

        public override bool update(in Vector ear, float dt)
        {
            if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                position = position + velocity * dt;
            }

            update_priority(ear);
            return !is_finished();
        }
    }
}

public static partial class Sound
{
    public partial class StreamedSource
    {
        public override bool play(Archetype_Client.ISound? sound, int offset)
        {
            preload(sound);
            start(sound, offset);
            return IsOpen(stream);
        }

        public override bool preload(Archetype_Client.ISound? sound)
        {
            if (ClientDALib.StreamerStarted)
            {
                stream = ClientStreamer.Open(sound!.get_file()!, DALib.Data, (uint)(IsLooping() ? 2 : 0));
                if (!IsOpen(stream))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to start streamer sound %s", "Lancer/cmn/Sound.cpp", 1411, sound.get_file());
                    return false;
                }
            }

            return true;
        }

        public override void stop()
        {
            if (stream != 0)
            {
                global::Liberty.Audio.Streamer.Stop(stream);
                global::Liberty.Audio.Streamer.Close(stream);
                stream = 0;
            }

            target = 0.0f;
            fade_time = -1.0f;
            base.stop();
        }

        public override void pause()
        {
            if (this != music && ClientDALib.StreamerStarted && IsOpen(stream))
            {
                paused = 1;
                global::Liberty.Audio.Streamer.Stop(stream);
            }
        }

        public override void resume()
        {
            if (this != music && ClientDALib.StreamerStarted && IsOpen(stream))
            {
                global::Liberty.Audio.Streamer.Restart(stream);
                paused = 0;
            }
        }

        public override bool is_finished()
        {
            if (IsOpen(stream) && !is_faded_out())
            {
                global::Liberty.Audio.StreamStatus status = global::Liberty.Audio.Streamer.GetStatus(stream);
                if (status != global::Liberty.Audio.StreamStatus.Completed && status != global::Liberty.Audio.StreamStatus.Invalid)
                {
                    return base.is_finished();
                }
            }

            return true;
        }

        public override void set_volume(float volume)
        {
            this.volume = ClampVolume(volume);
            fade(this.volume, 0.0f);
            update_volume();
        }

        public override void set_pan(float pan)
        {
            this.pan = pan < -10000.0f ? -10000.0f : (pan > 10000.0f ? 10000.0f : pan);
            if (stream != 0)
            {
                int value = 0;
                GetPan(out value);
                if (value < -10000)
                {
                    value = -10000;
                }
                else if (value > 10000)
                {
                    value = 10000;
                }

                global::Liberty.Audio.Streamer.SetPan(stream, value);
            }
        }

        public override void set_loop(bool loop)
        {
            if (loop == IsLooping())
            {
                return;
            }

            if (IsOn() && loop)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: streamed source %s attributes changing _after_ the stream was started", "Lancer/cmn/Sound.cpp", 1504, arch!.get_file());
            }

            looping = (byte)(loop ? 1 : 0);
        }

        public override bool is_faded_out()
        {
            return stop_when_faded && volume <= target;
        }

        public override bool update(in Vector ear, float dt)
        {
            update_priority(ear);
            if (is_finished())
            {
                return false;
            }

            float level = volume;
            if (Sound_Fade(level, target, dt, ref fade_time, ref level))
            {
                volume = ClampVolume(level);
            }

            update_volume();
            return true;
        }

        public bool start(Archetype_Client.ISound? sound, int offset)
        {
            if (ClientDALib.StreamerStarted && IsOpen(stream) && base.play(sound, offset))
            {
                update_volume();
                global::Liberty.Audio.Streamer.Restart(stream);
                if (global::Liberty.Audio.Streamer.GetStatus(stream) == global::Liberty.Audio.StreamStatus.Invalid)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Bad streamer status upon starting sound %s", "Lancer/cmn/Sound.cpp", 1542, sound!.get_file());
                }
            }

            return IsOpen(stream);
        }

        public void update_volume()
        {
            if (stream == 0 || arch == null)
            {
                return;
            }

            float total = (ClassAttenuation(this) + arch.get_attenuation() + volume) * 100.0f;
            int value;
            if (total < -9600.0f)
            {
                value = -9999;
            }
            else if (total > 0.0f)
            {
                value = 0;
            }
            else
            {
                value = FloatToInt(total);
            }

            global::Liberty.Audio.Streamer.SetVolume(stream, value);
        }
    }
}

public static partial class Globals
{
    public static bool Sound_Fade(float level, float target, float dt, ref float time_left, ref float result)
    {
        if (time_left < 0.0f)
        {
            return false;
        }

        time_left -= dt;
        if (time_left <= 0.0f)
        {
            time_left = -1.0f;
            result = target;
            return true;
        }

        float from = global::System.MathF.Exp(level * 0.23025851f);
        float to = global::System.MathF.Exp(target * 0.23025851f);
        float power = from + (to - from) * (dt / (time_left + dt));
        if (power <= 2.51189e-10f)
        {
            result = SILENCE;
            return true;
        }

        result = (float)(10.0 * global::System.Math.Log10(power));
        return true;
    }

    public static bool Sound_AddRef(in ID_String nickname, int unused)
    {
        bool loaded = false;
        if (!nickname.IsEmpty())
        {
            Archetype_Client.ISound? sound = SoundArch_Find(nickname);
            if (sound != null)
            {
                loaded = sound.AddRef();
            }
        }

        return loaded;
    }

    public static void Sound_Release(in ID_String nickname)
    {
        if (!nickname.IsEmpty())
        {
            Archetype_Client.ISound? sound = SoundArch_Find(nickname);
            if (sound != null)
            {
                sound.Release();
            }
        }
    }

    public static int Sound_ReadConfig(string? file)
    {
        int result = -1;
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return result;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("CFG"))
            {
                continue;
            }

            result = 0;
            while (ini.read_value())
            {
                if (ini.is_value("COCKPIT_ATTENUATION"))
                {
                    cockpitAttenuation = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_rtc_down_by"))
                {
                    duckingRtcDownBy = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_rtc_down_time"))
                {
                    duckingRtcDownTime = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_rtc_up_time"))
                {
                    duckingRtcUpTime = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_spaceflight_down_by"))
                {
                    duckingSpaceflightDownBy = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_spaceflight_down_time"))
                {
                    duckingSpaceflightDownTime = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_spaceflight_up_time"))
                {
                    duckingSpaceflightUpTime = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_comm_down_by"))
                {
                    duckingCommDownBy = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_comm_down_time"))
                {
                    duckingCommDownTime = ini.get_value_float(0);
                }
                else if (ini.is_value("ducking_comm_up_time"))
                {
                    duckingCommUpTime = ini.get_value_float(0);
                }
                else if (ini.is_value("music_fade_time"))
                {
                    musicFadeTime = ini.get_value_float(0);
                }
                else if (ini.is_value("cross_fade_silence"))
                {
                    crossFadeSilence = ini.get_value_float(0);
                }
                else if (ini.is_value("spaceflight_dialogue_pan_range"))
                {
                    spaceflightDialoguePanRange = ini.get_value_float(0);
                }
                else if (ini.is_value("spaceflight_dialogue_pan_factor"))
                {
                    spaceflightDialoguePanFactor = ini.get_value_float(0);
                }
                else if (ini.is_value("ear_doppler_factor"))
                {
                    if (ClientDALib.Sound != null)
                    {
                        ClientDALib.Sound.SetEarDopplerFactor(ini.get_value_float(0));
                    }
                }
                else if (ini.is_value("ear_rolloff_factor"))
                {
                    if (ClientDALib.Sound != null)
                    {
                        ClientDALib.Sound.SetEarRolloffFactor(ini.get_value_float(0));
                    }
                }
            }
        }

        return result;
    }

    public static int Sound_CountPlaying(Archetype_Client.ISound? sound)
    {
        int count = 0;
        foreach (var source in sounds)
        {
            if (source!.arch == sound)
            {
                count++;
            }
        }

        return count;
    }

    public static void Sound_SetViewMode(int mode)
    {
        viewMode = mode;
    }

    internal static Vector Sound_Update_ear = new(0.0f, 0.0f, 0.0f);

    public static void Sound_Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        activeCount = 0;
        Sound_Fade(duckLevel, duckTarget, dt, ref duckTime, ref duckLevel);

        if (camera != null)
        {
            Sound_Update_ear = camera.Position;
            if (ClientDALib.Sound != null)
            {
                ClientDALib.Sound.SetEarOrientation(camera.Orientation);
                ClientDALib.Sound.SetEarPosition(Sound_Update_ear);
                EngineCamera? current = (EngineCamera?)GetCurrentCamera();
                if (current != null)
                {
                    Vector velocity = current.get_look_pos();
                    ClientDALib.Sound.SetEarVelocity(velocity);
                }
            }
        }
        else if (ClientDALib.Sound != null)
        {
            Sound_Update_ear = ClientDALib.Sound.GetEarPosition();
        }

        int max_sounds = (int)MAX_ACTIVE_SOUNDS;
        if (GetConfigOption((int)CONFIG_AUDIO) != 0)
        {
            int count = PerfOptions.GetMaxSubmittedSounds();
            max_sounds = (int)(count < (int)MAX_ACTIVE_SOUNDS ? (uint)count : MAX_ACTIVE_SOUNDS);
            if (max_sounds < MIN_ACTIVE_SOUNDS)
            {
                max_sounds = MIN_ACTIVE_SOUNDS;
            }
        }

        for (var it = sounds.rbegin(); it != sounds.rend(); )
        {
            Sound.Source? source = it.Value;
            ++it;
            if (!source!.is_paused() && source.update(Sound_Update_ear, dt) && source.managed != 0)
            {
                if (source.priority != maxPriority && activeCount < MAX_ACTIVE_SOUNDS)
                {
                    activeSounds[activeCount++] = source;
                }
                else if (source.started == 0)
                {
                    source.Start();
                }
            }
        }

        if (ClientDALib.Sound != null)
        {
            Std.sort(new global::System.Span<Sound.Source?>(activeSounds, 0, (int)activeCount), (Sound.Source? a, Sound.Source? b) =>
            {
                return a!.get_priority() > b!.get_priority();
            });

            if (activeCount > (uint)max_sounds)
            {
                activeCount = (uint)max_sounds;
            }

            ISoundSource?[] active = new ISoundSource?[MAX_ACTIVE_SOUNDS];
            for (uint i = 0; i < activeCount; i++)
            {
                if (activeSounds[i]!.started == 0)
                {
                    activeSounds[i]!.Start();
                }

                active[i] = activeSounds[i];
            }

            ClientDALib.Sound.SetActiveSounds(active, activeCount);
            ClientDALib.Sound.Update();
        }

        for (var it = sounds.begin(); it != sounds.end(); )
        {
            Sound.Source? source = it.Value;
            ++it;
            if (!source!.is_paused() && source.is_finished())
            {
                source.stop();
            }
        }
    }

    public static void Sound_StopAllBut(Archetype_Client.ISound? sound)
    {
        if (music != null)
        {
            music.stop();
            music.Release();
            music = null;
        }

        if (ambience != null)
        {
            ambience.stop();
            ambience.Release();
            ambience = null;
        }

        for (var it = sounds.begin(); it != sounds.end(); )
        {
            Sound.Source? source = it.Value;
            ++it;
            if (sound != source!.arch)
            {
                source.stop();
            }
        }

        if (ClientDALib.Sound != null)
        {
            ClientDALib.Sound.Update();
        }

        duckTarget = 0.0f;
        duckLevel = 0.0f;
        duckCount = 0;
        duckTime = -1.0f;
    }

    public static void Sound_Shutdown()
    {
        Sound_StopAllBut(null);
        if (sourceCount != 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: sound reference count leaks detected: %d sounds", "Lancer/cmn/Sound.cpp", 612, sourceCount);
        }

    }

    public static void Sound_PauseAll()
    {
        foreach (var source in sounds)
        {
            source!.pause();
        }
    }

    public static void Sound_ResumeAll()
    {
        foreach (var source in sounds)
        {
            if (source!.is_paused())
            {
                source.resume();
            }
        }
    }

    public static void Sound_StopAll(Archetype_Client.ISound? sound)
    {
        for (var it = sounds.begin(); it != sounds.end(); )
        {
            Sound.Source? source = it.Value;
            ++it;
            if (source!.arch == sound)
            {
                source.stop();
            }
        }
    }

    public static bool Sound_PlayOnce(Archetype_Client.ISound? sound, SoundParams? @params, ref Sound.Source? instance)
    {
        if (Sound_CountPlaying(sound) != 0)
        {
            return false;
        }

        return Sound_Play(sound, @params, ref instance, false);
    }

    public static void Sound_PlayOrRestart(Archetype_Client.ISound? sound, SoundParams? @params, ref Sound.Source? instance)
    {
        foreach (var source in sounds)
        {
            if (source!.arch == sound)
            {
                source.set_offset(0);
                return;
            }
        }

        Sound_Play(sound, @params, ref instance, false);
    }

    public static bool Sound_Play(Archetype_Client.ISound? sound, SoundParams? @params, ref Sound.Source? instance, bool preload)
    {
        if (sound == null)
        {
            return false;
        }

        Sound.Source source;
        if (!sound.is_streamed() && !(@params != null && @params.streamed != 0))
        {
            if (@params != null && @params.is_3d != 0)
            {
                source = new Sound.Source3D();
            }
            else
            {
                source = new Sound.Source(1);
            }
        }
        else
        {
            source = new Sound.StreamedSource();
        }

        if (@params != null)
        {
            source.inside = @params.inside;
            source.looping = @params.loop;
            source.volume = @params.volume;
            source.set_position(@params.position);
        }

        source.pitch = sound.get_pitch();

        int offset = @params != null ? @params.offset : 0;
        bool played;
        if (!preload)
        {
            played = source.play(sound, offset);
        }
        else
        {
            played = source.preload(sound);
        }

        if (played && !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref instance))
        {
            source.AddRef();
            instance = source;
        }

        source.Release();
        return played;
    }

    public static bool Sound_PlayMusic(in ID_String nickname, bool loop, float fade_time)
    {
        return CrossFade(ref music, SOUND_MUSIC, nickname, loop, fade_time);
    }

    public static bool Sound_PlayAmbience(in ID_String nickname, bool loop, float fade_time)
    {
        return CrossFade(ref ambience, SOUND_AMBIENCE, nickname, loop, fade_time);
    }

    public static bool Sound_GetMusic(ref Sound.Source? instance)
    {
        if (music == null)
        {
            return false;
        }

        instance = music;
        music.AddRef();
        return true;
    }

    public static bool Sound_GetAmbient(ref Sound.Source? instance)
    {
        if (ambience == null)
        {
            return false;
        }

        instance = ambience;
        ambience.AddRef();
        return true;
    }

    public static void Sound_GetDefaults(ref float level, ref float fade_time, ref float music_fade_time)
    {
        bool cutScene = viewMode == VIEW_CUT_SCENE;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref level))
        {
            level = cutScene ? duckingRtcDownBy : duckingSpaceflightDownBy;
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref fade_time))
        {
            fade_time = cutScene ? duckingRtcDownTime : duckingSpaceflightDownTime;
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref music_fade_time))
        {
            music_fade_time = musicFadeTime;
        }
    }

    public static void Sound_FadeMusic(int unused, float level, float time)
    {
        FadeStream(music, level, time);
    }

    public static void Sound_FadeAmbience(int unused, float level, float time)
    {
        FadeStream(ambience, level, time);
    }

    public static void Sound_DuckBegin()
    {
        if (duckCount == 0)
        {
            duckTime = duckingSpaceflightDownTime;
            duckTarget = duckingSpaceflightDownBy;
        }

        duckCount++;
    }

    public static void Sound_DuckEnd()
    {
        if (--duckCount == 0)
        {
            duckTarget = 0.0f;
            duckTime = duckingSpaceflightUpTime;
        }
    }

    public static void Sound_SetMusicVolume(float volume)
    {
        musicVolume = VolumeToLevel(volume);
    }

    public static void Sound_SetAmbientVolume(float volume)
    {
        ambienceVolume = VolumeToLevel(volume);
    }

    public static void Sound_SetSfxVolume(float volume)
    {
        sfxVolume = VolumeToLevel(volume);
    }

    public static void Sound_SetInterfaceVolume(float volume)
    {
        interfaceVolume = VolumeToLevel(volume);
    }

    public static void Sound_SetVoiceVolume(float volume)
    {
        voiceVolume = VolumeToLevel(volume);
    }

    public static void CensusSoundConfig(CensusWriter census)
    {
        census.section("client.sound_config");
        using CensusScope scope = new(census, "sound_config");
        census.real("cockpit_attenuation", cockpitAttenuation);
        census.real("ducking_rtc_down_by", duckingRtcDownBy);
        census.real("ducking_rtc_down_time", duckingRtcDownTime);
        census.real("ducking_rtc_up_time", duckingRtcUpTime);
        census.real("ducking_spaceflight_down_by", duckingSpaceflightDownBy);
        census.real("ducking_spaceflight_down_time", duckingSpaceflightDownTime);
        census.real("ducking_spaceflight_up_time", duckingSpaceflightUpTime);
        census.real("ducking_comm_down_by", duckingCommDownBy);
        census.real("ducking_comm_down_time", duckingCommDownTime);
        census.real("ducking_comm_up_time", duckingCommUpTime);
        census.real("music_fade_time", musicFadeTime);
        census.real("cross_fade_silence", crossFadeSilence);
        census.real("spaceflight_dialogue_pan_range", spaceflightDialoguePanRange);
        census.real("spaceflight_dialogue_pan_factor", spaceflightDialoguePanFactor);
    }
}

internal static partial class Sound_cpp
{
    internal const float SILENCE = -96.0f;
    internal const float INAUDIBLE = -1e10f;
    internal const uint MAX_ACTIVE_SOUNDS = 128;
    internal const int MIN_ACTIVE_SOUNDS = 8;
    internal const float DEFAULT_FADE = 1e8f;
    internal const float maxPriority = 3.4028234663852886e+38f;
    internal const float flatPriority = 100.0f;
    internal const int VIEW_OUTSIDE = 1;
    internal const int VIEW_COCKPIT = 2;
    internal const int VIEW_CUT_SCENE = 3;
    internal static float musicFadeTime = 3.0f;
    internal static float crossFadeSilence = -96.0f;
    internal static float duckingRtcDownBy = -10.0f;
    internal static float duckingRtcDownTime = 0.25f;
    internal static float duckingRtcUpTime = 1.0f;
    internal static float duckingSpaceflightDownBy = -6.0f;
    internal static float duckingSpaceflightDownTime = 0.2f;
    internal static float duckingSpaceflightUpTime = 0.75f;
    internal static float cockpitAttenuation = 0.0f;
    internal static float duckTime = -1.0f;
    internal static float duckTarget = 0.0f;
    internal static float duckLevel = 0.0f;
    internal static int duckCount = 0;
    internal static int viewMode = 0;
    internal static Sound.StreamedSource? music;
    internal static Sound.StreamedSource? ambience;
    internal static int sourceCount = 0;
    internal static float musicVolume;
    internal static float ambienceVolume;
    internal static float sfxVolume;
    internal static float interfaceVolume;
    internal static float voiceVolume;
    internal static StdList<Sound.Source?> sounds = new();
    internal static Sound.Source?[] activeSounds = new Sound.Source?[128];
    internal static uint activeCount = 0;

    internal static float VolumeToLevel(float volume)
    {
        float level = SILENCE;
        if (volume > 0.0012886f)
        {
            level = global::System.MathF.Log(volume) * 14.42695f;
        }

        return level;
    }

    internal static float ClampVolume(float volume)
    {
        return volume < -96.0 ? -96.0f : (volume > 0.0 ? 0.0f : volume);
    }

    internal static float ClassAttenuation(Sound.Source? source)
    {
        float view = 0.0f;
        float level = 0.0f;
        switch (source!.type)
        {
            case SOUND_SFX:
                view = source.get_view_attenuation(viewMode);
                level = duckLevel + sfxVolume;
                break;

            case SOUND_DUCKED_VOICE:
                level = voiceVolume + duckLevel;
                break;

            case SOUND_INTERFACE:
                if (viewMode == VIEW_OUTSIDE)
                {
                    view = INAUDIBLE;
                }
                else
                {
                    level = interfaceVolume;
                }
                break;

            case SOUND_VOICE:
                level = voiceVolume;
                break;

            case SOUND_MUSIC:
                level = musicVolume + duckLevel;
                break;

            case SOUND_AMBIENCE:
                view = source.get_view_attenuation(viewMode);
                level = ambienceVolume + duckLevel;
                break;
        }

        return level + view;
    }

    internal static void RemoveSource(Sound.Source? source)
    {
        if (!source!.IsOn())
        {
            return;
        }

        if (source.managed != 0)
        {
            source.arch!.Release();
            ClientDALib.Sound!.RemoveActiveSound(source);
        }

        sounds.erase(source.node!.Value);
        source.node = null;
        source.Release();
    }

    internal static void AddSource(Sound.Source? source)
    {
        source!.AddRef();
        source.node = sounds.insert(sounds.end(), source);
    }

    internal static bool CrossFade(ref Sound.StreamedSource? stream, int type, in ID_String nickname, bool loop, float fade_time)
    {
        float silence = crossFadeSilence;
        float time = musicFadeTime;
        if (fade_time >= 0.0)
        {
            time = fade_time;
        }

        if (stream != null)
        {
            if (!nickname.IsEmpty() && stream.arch == SoundArch_Find(nickname))
            {
                return true;
            }

            stream.fade(silence, time);
            stream.stop_when_faded = true;
            stream.Release();
            stream = null;
        }

        if (nickname.IsEmpty())
        {
            return false;
        }

        SoundParams @params = new();
        @params.loop = (byte)(loop ? 1 : 0);
        @params.streamed = 1;
        @params.volume = silence;
        Sound.Source? source = null;
        if (!Sound_Play(SoundArch_Find(nickname), @params, ref source, false))
        {
            return false;
        }

        stream = (Sound.StreamedSource)source!;
        stream.type = type;
        stream.fade(0.0f, time);
        return true;
    }

    internal static void FadeStream(Sound.StreamedSource? source, float level, float time)
    {
        if (source == null)
        {
            return;
        }

        if (level > DEFAULT_FADE)
        {
            level = viewMode == VIEW_CUT_SCENE ? duckingRtcDownBy : duckingSpaceflightDownBy;
        }

        if (time > DEFAULT_FADE)
        {
            time = viewMode == VIEW_CUT_SCENE ? duckingRtcDownTime : duckingSpaceflightDownTime;
        }

        source.fade(level, time);
    }

    internal static bool HasEnded(Sound.Source? source)
    {
        if (source!.arch == null || (ClientDALib.Sound == null && source.managed != 0))
        {
            return true;
        }

        if (source.started == 0 || source.managed == 0)
        {
            return false;
        }

        if (source.arch.get_handle() == -1)
        {
            return true;
        }

        uint now = ClientDALib.Sound!.GetCurrentTimeMs();
        uint length = (uint)source.get_length();
        return source.start_time + length < now;
    }

    internal static bool IsOpen(int stream)
    {
        return stream != 0 && stream != -1;
    }
}
