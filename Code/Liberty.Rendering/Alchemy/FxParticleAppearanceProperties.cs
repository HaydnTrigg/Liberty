namespace Liberty.Rendering.Alchemy;

internal sealed class FxParticleAppearanceProperties : FxAppearanceProperties
{
    public string? LifeName = "";

    public string? DeathName = "";

    public bool UseDynamicRotation;

    public bool SmoothRotation;

    public override void SetBool(uint key, bool value)
    {
        switch (key)
        {
            case FxPropertyKeys.ParticleAppearanceUseDynamicRotation:
                UseDynamicRotation = value;
                break;
            case FxPropertyKeys.ParticleAppearanceSmoothRotation:
                SmoothRotation = value;
                break;
        }
    }

    public override bool SetString(uint key, string? value)
    {
        switch (key)
        {
            case FxPropertyKeys.ParticleAppearanceLifeName:
                LifeName = value;
                return true;
            case FxPropertyKeys.ParticleAppearanceDeathName:
                DeathName = value;
                return true;
        }
        return base.SetString(key, value);
    }
}
