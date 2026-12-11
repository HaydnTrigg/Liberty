
using System;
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
        if (string.Equals(name, BackgroundAmbient, StringComparison.OrdinalIgnoreCase))
        {
            ambient = true;
            Sound_GetAmbient(ref sound);
            return;
        }
        if (string.Equals(name, BackgroundMusic, StringComparison.OrdinalIgnoreCase))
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
        if (string.Equals(name, CharacterLine5, StringComparison.OrdinalIgnoreCase) || string.Equals(name, CharacterLine6, StringComparison.OrdinalIgnoreCase) || string.Equals(name, CharacterLine1, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, CharacterLine2, StringComparison.OrdinalIgnoreCase))
        {
            line = character.get_line(name);
            rebuff = false;
        }
        if (string.Equals(name, CharacterLine3, StringComparison.OrdinalIgnoreCase) || string.Equals(name, CharacterLine4, StringComparison.OrdinalIgnoreCase))
        {
            line = character.get_line(name);
            rebuff = true;
        }

        if (name.StartsWith(TrentLinePrefix, StringComparison.OrdinalIgnoreCase))
        {
            int number = name.LastIndexOf('_');
            int count = LeadingNumber.Integer(name[(number + 1)..]);
            line = name[2..number] + GameRandom.Next(count);
            rebuff = false;
        }

        uint id = CreateID(line);
        VoiceProfile? profile = Voice_Find(voice_id);
        if (profile == null)
        {
            GameLog.Error($"Lancer/gf/ScriptSound.cpp(123) : *** ERROR: Voice profile {voice_id} does not exist\n");
            return;
        }

        Archetype_Client.ISound? found = profile.find_line(id);
        if (found == null)
        {
            GameLog.Error($"Lancer/gf/ScriptSound.cpp(130) : *** ERROR: Voice profile {profile.get_name()} ({voice_id:x}) does not support message {line}");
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
            GameLog.Error($"Lancer/gf/ScriptSound.cpp(171) : *** ERROR: Speaker name {speaker} for sound {name} in script {script.name} does not match any entity names, sound cannot play");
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
        StopSound();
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
                @params.streamed = false;
                @params.is_3d = spatial;
                @params.loop = (sound.Flags & global::Liberty.Engine.Thorn.ThornEventFlags.LoopSound) != 0;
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

    public override void StopSound()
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

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
    {
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Attenuation) != 0)
        {
            apply_attenuation(props.Attenuation);
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Pan) != 0)
        {
            pan = props.Pan;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.DMin) != 0)
        {
            dmin = props.DMin;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.DMax) != 0)
        {
            dmax = props.DMax;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AIn) != 0)
        {
            ain = props.AIn;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AOut) != 0)
        {
            aout = props.AOut;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AtOut) != 0)
        {
            atout = props.AtOut;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.RMix) != 0)
        {
            rmix = props.RMix;
        }
        update_sound();
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
    {
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Attenuation) != 0)
        {
            props.Attenuation = attenuation;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Pan) != 0)
        {
            props.Pan = pan;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.DMin) != 0)
        {
            props.DMin = dmin;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.DMax) != 0)
        {
            props.DMax = dmax;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AIn) != 0)
        {
            props.AIn = ain;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AOut) != 0)
        {
            props.AOut = aout;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.AtOut) != 0)
        {
            props.AtOut = atout;
        }
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.RMix) != 0)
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

    public override void StopSound()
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

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
    {
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Attenuation) != 0)
        {
            set_attenuation(props.Attenuation);
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
    {
        if ((propertyMask & global::Liberty.Engine.Thorn.AudioProperties.Attenuation) != 0)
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
            GameLog.Warning($"Lancer/gf/ScriptSound.cpp(414) : *** WARNING: invalid sound reference to name {entity.Label}");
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

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
    {
        if (reference != null)
        {
            reference.SetProperties(props, propertyMask);
            return;
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, global::Liberty.Engine.Thorn.AudioProperties propertyMask)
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
