namespace Liberty.Rendering.Alchemy;

internal class FxEmitterProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Frequency = FxAnimatedSingleRamp.Constant(100.0f);

    public readonly FxAnimatedSingleRamp MaxParticles = FxAnimatedSingleRamp.Constant(10000.0f);

    public readonly FxAnimatedSingleRamp InitialLifeSpan = FxAnimatedSingleRamp.Constant(2.0f);

    public readonly FxAnimatedSingleRamp Pressure = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp EmitCount = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp VelocityApproach = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxRampSingleRamp LodCurve = FxRampSingleRamp.Constant(1.0f);

    public int InitialParticles;

    public override void SetInt(FxPropertyKey key, int value)
    {
        if (key != FxPropertyKey.EmitterInitialParticles)
        {
            return;
        }
        InitialParticles = value;
    }

    public override FxRampSingleRamp? GetRampSingleRamp(FxPropertyKey key) => key == FxPropertyKey.EmitterLodCurve ? LodCurve : null;

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(FxPropertyKey key) => key switch
    {
        FxPropertyKey.EmitterFrequency => Frequency,
        FxPropertyKey.EmitterMaxParticles => MaxParticles,
        FxPropertyKey.EmitterEmitCount => EmitCount,
        FxPropertyKey.EmitterPressure => Pressure,
        FxPropertyKey.EmitterInitialLifeSpan => InitialLifeSpan,
        FxPropertyKey.EmitterVelocityApproach => VelocityApproach,
        _ => null,
    };
}
