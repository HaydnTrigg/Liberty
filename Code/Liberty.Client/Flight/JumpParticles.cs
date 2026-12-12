namespace Liberty.Client.Flight;

public class JumpParticles : ParticleEffect
{
    public JumpParticles() : base(EffectTypes.JumpEffects)
    {
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Shown = true;
        return Shown;
    }
}
