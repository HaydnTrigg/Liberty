using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class MissionLoot
{
    public MissionLoot()
    {
        Id = ObjectId.None;
        RelativeOffset = new Vector(0.0f, 0.0f, 0.0f);
        RelativePosition = false;
        IsMissionLoot = false;
    }

    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public ObjectId Id;

    public SpaceObjects.LootInfo Loot = new();

    public string RelativeObject { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public Vector RelativeOffset;

    public bool RelativePosition;

    public List<uint> Labels = new();

    public bool IsMissionLoot;

    public MissionLoot Clone()
    {
        MissionLoot copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionLoot other)
    {
        Name = other.Name;
        Id = other.Id;
        Loot.CopyFrom(other.Loot);
        RelativeObject = other.RelativeObject;
        RelativeOffset = other.RelativeOffset;
        RelativePosition = other.RelativePosition;
        Labels.Clear();
        Labels.AddRange(other.Labels);
        IsMissionLoot = other.IsMissionLoot;
    }

    public bool HasLabel(uint label)
    {
        return Labels.Contains(label);
    }
}
