
namespace Liberty.Client;

public partial class CliThruster : ClientEquip
{
    public EffectInstance flame = new();

    protected override void Destruct()
    {
        flame.Delete();
        base.Destruct();
    }
}

public partial class CliThrusterSound : Sound.Source
{
    public Archetype_Client.ISound? sound()
    {
        if (exterior)
        {
            return exteriorSound != null ? exteriorSound : interiorSound;
        }
        return interiorSound != null ? interiorSound : exteriorSound;
    }

    public void set_exterior(bool value)
    {
        if (exterior != value)
        {
            if (!exterior)
            {
                exterior = true;
            }
            else
            {
                exterior = false;
                if (interiorSound == null)
                {
                    interiorSound = SoundArch_Find(ThrusterEquipConsts.INTERIOR_SOUND_NAME);
                    if (interiorSound != null)
                    {
                        interiorSound.AddRef();
                    }
                }
            }
            stop();
        }
    }

    public Ship? ship;
    public Vector position;
    public float unknown40;
    public bool exterior;
    public Archetype_Client.ISound? interiorSound;
    public Archetype_Client.ISound? exteriorSound;
}
