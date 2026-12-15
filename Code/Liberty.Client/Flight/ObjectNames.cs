using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class ObjectNames
{
    public static StringId GetNameResourceId(SimpleObject? simple)
    {
        if (simple == null)
        {
            return StringId.None;
        }
        if (Ship.Cast(simple) != null)
        {
            return simple.GetArchetype().IdsName;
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
