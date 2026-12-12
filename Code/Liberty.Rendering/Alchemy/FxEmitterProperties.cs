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

    public override void SetInt(uint key, int value)
    {
        if (key != FxPropertyKeys.EmitterInitialParticles)
        {
            return;
        }
        InitialParticles = value;
    }

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.EmitterLodCurve ? LodCurve : null;

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.EmitterFrequency => Frequency,
        FxPropertyKeys.EmitterMaxParticles => MaxParticles,
        FxPropertyKeys.EmitterEmitCount => EmitCount,
        FxPropertyKeys.EmitterPressure => Pressure,
        FxPropertyKeys.EmitterInitialLifeSpan => InitialLifeSpan,
        FxPropertyKeys.EmitterVelocityApproach => VelocityApproach,
        _ => null,
    };
}
