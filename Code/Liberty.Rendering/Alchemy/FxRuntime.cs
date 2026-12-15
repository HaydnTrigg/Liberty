namespace Liberty.Rendering.Alchemy;

public sealed class FxRuntime(FxNodeLibrary nodeLibrary, FxEffectLibrary effectLibrary)
{
    public FxNodeLibrary NodeLibrary { get; } = nodeLibrary;

    public FxEffectLibrary EffectLibrary { get; } = effectLibrary;

    public IFxMeshFactory? MeshFactory { get; set; }
}
