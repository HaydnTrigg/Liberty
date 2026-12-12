using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class PerpParticle : FxParticle<PerpParticle>
{
    public FxPerpAppearance Owner = null!;

    public Vector UpDirection;
}
