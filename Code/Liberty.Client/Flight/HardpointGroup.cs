namespace Liberty.Client.Flight;

public class HardpointGroup
{
    public HardpointGroup(string? hardpoint, int group)
    {
        this.Hardpoint = hardpoint!;
        this.Group = group;
    }

    public string Hardpoint = "";
    public int Group;
}
