namespace Liberty.Rendering.Alchemy;

internal sealed class FxParticleAppearanceProperties : FxAppearanceProperties
{
    public string? LifeName = "";

    public string? DeathName = "";

    public bool UseDynamicRotation;

    public bool SmoothRotation;

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.ParticleAppearanceUseDynamicRotation:
                UseDynamicRotation = value;
                break;
            case FxPropertyKey.ParticleAppearanceSmoothRotation:
                SmoothRotation = value;
                break;
        }
    }

    public override bool SetString(FxPropertyKey key, string? value)
    {
        switch (key)
        {
            case FxPropertyKey.ParticleAppearanceLifeName:
                LifeName = value;
                return true;
            case FxPropertyKey.ParticleAppearanceDeathName:
                DeathName = value;
                return true;
        }
        return base.SetString(key, value);
    }
}
