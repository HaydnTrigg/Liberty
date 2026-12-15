namespace Liberty.Client.Interface;

public class ShipViewHardpoint
{
    public ShipViewHardpoint(StringId ids, string name, HardpointKind kind, int group, int order = 0)
    {
        this.Ids = ids;
        this.Name = name;
        this.Order = order;
        this.Kind = kind;
        this.Group = group;
    }

    public StringId Ids;

    public string Name = "";

    public int Order;

    public HardpointKind Kind;

    public int Group;
}
