namespace Liberty.Client.Bases;

public class DeformMotion
{
    public int Instance;

    public uint Id;

    public int EventId;
    public bool Active;

    public DeformMotion()
    {
        Instance = -1;
        Id = 0;
        EventId = -1;
        Active = false;
    }
}
