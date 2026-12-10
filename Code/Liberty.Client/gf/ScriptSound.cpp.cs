
namespace Liberty.Client;
using static Liberty.Client.ScriptSound_cpp;

public partial class Thorn_Sound
{
    public Thorn_Sound(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        name = null;
        speaker = null;
        voice = false;
        spatial = false;
        ambient = false;
        music = false;
        rebuff = false;
        arch = null;
        sound = null;
        sequence_volume = false;
        attenuation = 0;
        pan = 0;
        dmin = 1.0e9f;
        dmax = 1.0e9f;
        ain = 360;
        aout = 360;
        atout = 0;
        rmix = 0;
        frame.pos = new Vector(0.0f, 0.0f, 0.0f);
        frame.orient = Matrix3.Identity;
    }

    protected override void Destruct()
    {
        malloc_strfree(ref name);
        malloc_strfree(ref speaker);
        if (!is_background())
        {
            release();
        }
        else if (sound != null)
        {
            sound.Release();
            sound = null;
        }
        base.Destruct();
    }

    public void init(string? name, bool voice)
    {
        malloc_strcpy(ref this.name, name);
        this.voice = voice;
        if (CRuntime.StrICmp(name, BackgroundAmbient) == 0)
        {
            ambient = true;
            Sound_GetAmbient(ref sound);
            return;
        }
        if (CRuntime.StrICmp(name, BackgroundMusic) == 0)
        {
            music = true;
            Sound_GetMusic(ref sound);
            return;
        }
        if (!this.voice && this.name != null && this.name.Length != 0)
        {
            arch = SoundArch_Find(new ID_String(this.name));
        }
    }

    public void load_voice(uint voice_id, CharacterObject? character)
    {
        if (!voice || name == null || name.Length == 0)
        {
            return;
        }

        string? line = name;
        if (CRuntime.StrICmp(name, CharacterLine5) == 0 || CRuntime.StrICmp(name, CharacterLine6) == 0 || CRuntime.StrICmp(name, CharacterLine1) == 0
            || CRuntime.StrICmp(name, CharacterLine2) == 0)
        {
            line = character.get_line(name);
            rebuff = false;
        }
        if (CRuntime.StrICmp(name, CharacterLine3) == 0 || CRuntime.StrICmp(name, CharacterLine4) == 0)
        {
            line = character.get_line(name);
            rebuff = true;
        }

        if (CRuntime.StrICmp(name, TrentLinePrefix, TrentLinePrefix.Length) == 0)
        {
            string buffer = Text.Fit(name, 256 - 1);
            int number = buffer.LastIndexOf('_');
            int count = CRuntime.atoi(buffer.Substring(number + 1));
            int value = CRuntime.rand() * count / 32768;
            buffer = buffer.Substring(0, number) + CRuntime._itoa(value, 10);
            line = buffer.Substring(2);
            rebuff = false;
        }

        uint id = CreateID(line);
        VoiceProfile? profile = Voice_Find(voice_id);
        if (profile == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Voice profile %u does not exist\n", "Lancer/gf/ScriptSound.cpp", 123, voice_id);
            return;
        }

        Archetype_Client.ISound? found = profile.find_line(id);
        if (found == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Voice profile %s (%x) does not support message %s", "Lancer/gf/ScriptSound.cpp", 130,
                profile.get_name(), voice_id, line);
            return;
        }
        arch = found;
    }

    public void set_speaker(string? speaker)
    {
        if (speaker != null)
        {
            malloc_strcpy(ref this.speaker, speaker);
        }
    }

    public void set_spatial(bool value)
    {
        spatial = value;
    }

    public override void link(global::System.Span<Thorn_Component?> components, int count)
    {
        if (!voice)
        {
            return;
        }

        uint voice_id = 0;
        CharacterObject? character = null;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            if (components[i] != null && components[i].get_speaker(speaker, ref voice_id, ref character))
            {
                found = true;
                break;
            }
        }
        if (!found)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Speaker name %s for sound %s in script %s does not match any entity names, sound cannot play",
                "Lancer/gf/ScriptSound.cpp", 171, speaker, name, script.name);
            return;
        }
        load_voice(voice_id, character);
    }

    public bool is_finished()
    {
        return sound != null && rebuff && sound.is_finished();
    }

    public override void SetPosition(Vector position)
    {
        frame.pos = position;
        update_sound();
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        frame.orient = orientation;
    }

    public override void GetPosition(ref Vector position)
    {
        position = frame.pos;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = frame.orient;
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        StopSound(sound);
        if (script.finished)
        {
            return true;
        }

        int offset = (int)(sound.StartTime - sound.EventTime + time);
        if (arch != null)
        {
            if (!arch.is_streamed())
            {
                SoundParams @params = new SoundParams();
                @params.streamed = 0;
                @params.is_3d = (byte)(spatial ? 1 : 0);
                @params.loop = (byte)((sound.Flags & global::Liberty.Engine.Thorn.ThornFlags.LoopSound) != 0 ? 1 : 0);
                @params.offset = offset;
                Sound_Play(arch, @params, ref this.sound, false);
            }
            else
            {
                this.sound = script.play_sound((uint)sound.EventId, offset);
            }
        }
        update_sound();
        return true;
    }

    public override void StopSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound)
    {
        if (!is_background())
        {
            release();
        }
    }

    public override void update_sound()
    {
        float volume = scriptSequences.get_volume();
        if (is_background() || !sequence_volume)
        {
            volume = 0;
        }
        if (sound != null)
        {
            sound.set_volume(volume + attenuation);
            sound.set_pan((float)(pan * 100.0));
            sound.set_position(frame.pos);
        }
    }

    public override void set_attenuation(float attenuation)
    {
        apply_attenuation(attenuation);
        update_sound();
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation)) != 0)
        {
            apply_attenuation(props.Attenuation);
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Pan)) != 0)
        {
            pan = props.Pan;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.DMin)) != 0)
        {
            dmin = props.DMin;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.DMax)) != 0)
        {
            dmax = props.DMax;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AIn)) != 0)
        {
            ain = props.AIn;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AOut)) != 0)
        {
            aout = props.AOut;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AtOut)) != 0)
        {
            atout = props.AtOut;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.RMix)) != 0)
        {
            rmix = props.RMix;
        }
        update_sound();
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation)) != 0)
        {
            props.Attenuation = attenuation;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Pan)) != 0)
        {
            props.Pan = pan;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.DMin)) != 0)
        {
            props.DMin = dmin;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.DMax)) != 0)
        {
            props.DMax = dmax;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AIn)) != 0)
        {
            props.AIn = ain;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AOut)) != 0)
        {
            props.AOut = aout;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.AtOut)) != 0)
        {
            props.AtOut = atout;
        }
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.RMix)) != 0)
        {
            props.RMix = rmix;
        }
    }
}

public partial class Thorn_PlayerEngineSound
{
    public Thorn_PlayerEngineSound(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        attenuation = 0;
    }

    public override void stop()
    {
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.stop_engine_sounds();
        }
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.start_engine_sounds();
        }
        return true;
    }

    public override void StopSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound)
    {
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.stop_engine_sounds();
        }
    }

    public override void set_attenuation(float attenuation)
    {
        this.attenuation = attenuation;
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.set_engine_sound_volume(attenuation);
        }
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation)) != 0)
        {
            set_attenuation(props.Attenuation);
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if ((propertyMask & (uint)(1 << (int)global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation)) != 0)
        {
            props.Attenuation = attenuation;
        }
    }
}

public partial class Thorn_SoundReference
{
    public Thorn_SoundReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        reference = scriptSequences.find(global::Liberty.Engine.Thorn.ThornEntityType.Sound, entity.Label);
        if (reference == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: invalid sound reference to name %s", "Lancer/gf/ScriptSound.cpp", 414, entity.Label);
        }
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        return true;
    }

    public override void set_attenuation(float attenuation)
    {
        if (reference != null)
        {
            reference.set_attenuation(attenuation);
            return;
        }
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if (reference != null)
        {
            reference.SetProperties(props, propertyMask);
            return;
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
        if (reference != null)
        {
            reference.GetProperties(ref props, propertyMask);
            return;
        }
    }
}

internal static partial class ScriptSound_cpp
{
    internal const string TrentLinePrefix = "$BGCS_Trent_";
}
