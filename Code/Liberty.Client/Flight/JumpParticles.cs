using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class JumpParticles : ParticleEffect
{
    public JumpParticles() : base(EffectType.JumpEffects)
    {
    }

    public override bool UpdateVisibility(float seconds, IRenderCamera? camera)
    {
        Shown = true;
        return Shown;
    }
}
