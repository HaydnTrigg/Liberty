
namespace Liberty.Client;

public partial class TractorEffect : Effect
{
    public TractorEffect() : base(EFT_TRACTORBEAM)
    {
        owner = null;
        color = new Vector(0.0f, 0.0f, 0.0f);
        line = null;
        bulb = null;
    }

    public override bool is_active()
    {
        return true;
    }

    public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return true;
    }

    public new CliTractor? owner;
    public Vector color;
    public Shape? line;
    public Shape? bulb;
}
