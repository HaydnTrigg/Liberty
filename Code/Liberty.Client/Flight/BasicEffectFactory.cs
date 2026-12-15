using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class BasicEffectFactory : CreateEffectFactory
{
    public override Effect? CreateEffect()
    {
        return new ParticleEffect(EffectType.None);
    }

    public override Sound.Source? CreateSound()
    {
        return new Sound.Source3D();
    }

    public override GameLight? CreateLight()
    {
        return new GameLight();
    }
}
