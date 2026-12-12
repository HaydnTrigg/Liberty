using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class DustParticle : FxParticle<DustParticle>
{
    public FLDustAppearance Owner = null!;

    public Vector ViewPosition;
}
