namespace Liberty.Client.Flight;

public class EffectReference
{
    public EffectReference() => Effect = null;

    public void CopyFrom(Effect other)
    {
        if (Effect != other)
        {
            Release();
            Effect = other;
            Effect.AddReference();
        }
    }

    public void Release()
    {
        if (Effect != null)
        {
            Effect.Release();
            Effect = null;
        }
    }

    public Effect? Effect;
}
