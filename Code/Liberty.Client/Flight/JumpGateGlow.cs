namespace Liberty.Client.Flight;

public class JumpGateGlow
{
    public bool Created;
    public float CreateTime;
    public Vector Position;
    public readonly EffectInstance Effect = new();

    public virtual void Delete() => Effect.Delete();
}
