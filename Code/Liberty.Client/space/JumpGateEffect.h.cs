
namespace Liberty.Client;

public partial class JumpGateGlow
{
    public JumpGateGlow()
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        created = false;
        time = 0.0f;
    }

    public bool created;
    public float time;
    public Vector position;
    public EffectInstance effect = new();

    protected virtual void Destruct()
    {
        effect.Delete();
    }

    public void Delete() => Destruct();
}

public partial class JumpGateEffect
{
    public JumpGateEffectDesc? get_desc()
    {
        return desc;
    }

    public JumpGateEffectDesc? desc;
    public Solar? solar;
    public float time;
    public Vector position;
    public bool closed;
    public EffectInstance effect = new();
    public JumpGateGlow[] glows = Arrays.New<JumpGateGlow>(5);
}
