using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class EffectParticle : FxParticle<EffectParticle>
{
    public Quaternion Rotation;

    [AllowNull]
    public FxEffect LifeEffect
    {
        get => field ?? throw new InvalidOperationException("The particle has no effect.");
        set;
    }

    public FxEffect? DeathEffect;
}
