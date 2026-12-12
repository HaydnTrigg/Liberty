namespace Liberty.Client.Interface;

public class ShipViewHardpoint
{
    public ShipViewHardpoint(int ids, string name, int kind, int group, int order = 0)
    {
        this.Ids = ids;
        this.Name = name;
        this.Order = order;
        this.Kind = kind;
        this.Group = group;
    }

    public int Ids;

    public string Name = "";

    public int Order;

    public int Kind;

    public int Group;
}
