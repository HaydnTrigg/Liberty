namespace Liberty.Rendering.Alchemy;

internal sealed class MeshParticle : FxParticle<MeshParticle>
{
    public FxMeshAppearance Owner = null!;

    public IFxMesh? Mesh;
}
