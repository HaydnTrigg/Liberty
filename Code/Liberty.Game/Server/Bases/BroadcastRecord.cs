namespace Liberty.Game.Server.Bases;

public class BroadcastRecord
{
    public bool IsFor(uint recipient)
    {
        return recipient == 0 || Client == 0 || Client == recipient;
    }

    public uint Client = 0;

    public bool Changed = false;
}
