
namespace Liberty.Client;

public partial class Thorn_Psys : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public AlchemyEffect effect = new();
    public VisEffectArch? arch;
    public Csys frame = new();
    public float sparam;
}

public partial class Thorn_PlayerEnginePsys : Thorn_Component
{
    public float sparam;
}
