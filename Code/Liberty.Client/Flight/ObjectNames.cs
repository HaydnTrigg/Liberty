using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class ObjectNames
{
    public static uint GetNameResourceId(SimpleObject? simple)
    {
        if (simple == null)
        {
            return 0;
        }
        if (Ship.Cast(simple) != null)
        {
            return simple.archetype!.IdsName;
        }
        return simple.GetName();
    }

    public static uint GetPilotName(SimpleObject? simple, WString name)
    {
        name.Assign("");
        Ship? ship = Ship.Cast(simple);
        if (ship != null)
        {
            name.Assign(ship.GetPilotName());
        }
        return name.Value != null ? (uint)name.Value.Length : 0;
    }
}
