namespace Liberty.Rendering.Alchemy;

public sealed class FxRuntime
{
    public FxNodeLibrary? NodeLibrary { get; set; }

    public FxEffectLibrary? EffectLibrary { get; set; }

    public IFxMeshFactory? MeshFactory { get; set; }
}
