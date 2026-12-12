using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class EffectParticle : FxParticle<EffectParticle>
{
    public FxParticleAppearance Owner = null!;

    public Quaternion Rotation;

    public FxEffect LifeEffect = null!;

    public FxEffect? DeathEffect;
}
