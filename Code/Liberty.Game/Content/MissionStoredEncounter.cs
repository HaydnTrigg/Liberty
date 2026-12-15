using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content;

public class MissionStoredEncounter
{
    public MissionStoredEncounter()
    {
        Leader = -1;
        ShipCount = 0;
        Behavior = null;
    }

    public IdString Owner = new();

    public int Leader;

    public Transform Transform = Transform.Identity;

    public int ShipCount;

    public List<(VectorSet<uint> Value, float Weight)> ShipTypes = new();

    public List<string> Names = new();

    public DirectiveList Objectives = new();

    public MetaBehavior? Behavior;

    public ShipAi.DirectivePriority ObjectListPriority;

    protected virtual void Destruct()
    {
        Objectives.Clear();
    }

    public void Delete() => Destruct();
}
