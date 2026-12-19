namespace Liberty.Engine.Thorn;

public sealed class ThornParticleSystemEntity : ThornEntity
{
    public float Parameter;

    internal float CurrentParameter;

    internal void SetParameter(float value)
    {
        CurrentParameter = value;
        Control?.SetParticleSystemParameter(CurrentParameter);
    }
}
