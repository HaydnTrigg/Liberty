namespace Liberty.Client.Flight;

public class JumpGateGlow
{
    public JumpGateGlow()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Created = false;
        CreateTime = 0.0f;
    }

    public bool Created;
    public float CreateTime;
    public Vector Position;
    public EffectInstance Effect = new();

    protected virtual void Destruct()
    {
        Effect.Delete();
    }

    public void Delete() => Destruct();
}
