
namespace Liberty.Client;

public partial class SceneLight
{
    public EngineLight? light;
    public byte group = 0;
}

public partial class AlchemyEffect
{
    public global::Liberty.Rendering.Alchemy.FxEffect? get_effect()
    {
        return effect;
    }

    public global::Liberty.Rendering.Alchemy.FxEffect? effect;
    public VisEffectArch? arch;
}
