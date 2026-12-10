
namespace Liberty.Client;

public partial class Thorn_Sound : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public override bool is_background()
    {
        return music || ambient;
    }

    public void apply_attenuation(float value)
    {
        attenuation = value;
        if (ambient)
        {
            scriptSequences.set_volume(value);
        }
    }

    public void release()
    {
        script.remove_sound(sound);
        if (sound != null)
        {
            sound.stop();
            sound.Release();
            sound = null;
        }
    }

    public string? name;
    public string? speaker;
    public bool voice;
    public bool spatial;
    public bool ambient;
    public bool music;
    public bool rebuff;
    public Archetype_Client.ISound? arch;
    public Sound.Source? sound;
    public bool sequence_volume;
    public float attenuation;
    public float pan;
    public float dmin;
    public float dmax;
    public uint ain;
    public uint aout;
    public float atout;
    public float rmix;
    public Csys frame = new();
}

public partial class Thorn_PlayerEngineSound : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public float attenuation;
}

public partial class Thorn_SoundReference : Thorn_Component
{
    public override void stop()
    {
        reference = null;
    }

    public override int get_instance()
    {
        if (reference != null)
        {
            return reference.get_instance();
        }
        return -1;
    }

    public override void StopSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound)
    {
    }

    public override void SetPosition(Vector position)
    {
        if (reference != null)
        {
            reference.SetPosition(position);
            return;
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.SetOrientation(orientation);
            return;
        }
    }

    public override void GetPosition(ref Vector position)
    {
        if (reference != null)
        {
            reference.GetPosition(ref position);
            return;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.GetOrientation(ref orientation);
            return;
        }
    }

    public new Thorn_Component? reference;
}
