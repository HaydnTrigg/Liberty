namespace Liberty.Rendering.Alchemy;

internal sealed class FxOrientedAppearanceProperties() : FxTexturedProperties(FxRampColorRamp.Constant(DefaultColor), AlphaBlend)
{
    public bool ViewingAngleFade;

    public readonly FxRampSingleRamp Scale = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Height = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp Width = FxRampSingleRamp.Constant(1.0f);

    public readonly FxAnimatedTransform ParticleTransform = new();

    public override void SetBool(FxPropertyKey key, bool value)
    {
        switch (key)
        {
            case FxPropertyKey.RectAppearanceViewingAngleFade:
                ViewingAngleFade = value;
                break;
            default:
                base.SetBool(key, value);
                break;
        }
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.RectAppearanceScale => Scale,
        FxPropertyKey.OrientedAppearanceHeight => Height,
        FxPropertyKey.OrientedAppearanceWidth => Width,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedTransform? GetTransform(FxPropertyKey key) => key == FxPropertyKey.MeshAppearanceParticleTransform ? ParticleTransform : base.GetTransform(key);
}
