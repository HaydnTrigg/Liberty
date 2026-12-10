
namespace Liberty.Client;

public partial class FlashLight : Effect
{
    public override bool is_active()
    {
        return thisFrame;
    }

    public new Archetype_Client.CliEQLight? arch;
    public float onFraction;
    public float rate;
    public float phase;
    public float intensity;
    public bool headlight;
    public QuadImage image = new();
    public HeadLight? light;
}

public partial class HeadLight : GameLight
{
    public HeadLight(FlashLight? owner)
    {
        this.owner = owner;
    }

    public FlashLight? owner;
}
