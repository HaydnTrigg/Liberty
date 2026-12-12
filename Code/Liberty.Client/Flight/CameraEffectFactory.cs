using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class CameraEffectFactory : CreateEffectFactory
{
    public override Effect? CreateEffect()
    {
        return new CameraFlash();
    }

    public override Sound.Source? CreateSound()
    {
        return new Sound.Source(true);
    }

    public override GameLight? CreateLight()
    {
        return new GameLight();
    }
}
