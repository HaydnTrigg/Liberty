using System.Collections.Generic;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public class MissionFormation
{
    public string Nickname { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public SystemInfo? System;

    public Transform Transform = Transform.Identity;

    public float RelativeAngle;

    public string RelativeObject { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public float RelativeDistance;

    public bool RelativePosition;

    public bool HasOrientation;

    public string ArrivalObject { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public ObjectId ArrivalObjectId;

    public int ArrivalIndex;

    public IdString Formation = new();

    public List<MissionShip> Ships = new();

    protected virtual void Destruct()
    {
        foreach (MissionShip ship in Ships)
        {
            ship.Delete();
        }
    }

    public void Delete() => Destruct();

    public MissionFormation Clone()
    {
        MissionFormation copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionFormation other)
    {
        Nickname = other.Nickname;
        System = other.System;
        Transform = other.Transform;
        RelativeAngle = other.RelativeAngle;
        RelativeObject = other.RelativeObject;
        RelativeDistance = other.RelativeDistance;
        RelativePosition = other.RelativePosition;
        HasOrientation = other.HasOrientation;
        ArrivalObject = other.ArrivalObject;
        ArrivalObjectId = other.ArrivalObjectId;
        ArrivalIndex = other.ArrivalIndex;
        Formation = other.Formation;
        if (Ships != other.Ships)
        {
            foreach (MissionShip ship in Ships)
            {
                ship.Delete();
            }
            Ships.Clear();
            foreach (MissionShip ship in other.Ships)
            {
                Ships.Add(ship.Clone());
            }
        }
    }

    public MissionFormation()
    {
        System = null;
        RelativeAngle = 0.0f;
        RelativeDistance = 2500.0f;
        RelativePosition = false;
        HasOrientation = false;
        ArrivalObjectId = ObjectId.None;
        ArrivalIndex = -1;
        Formation = new IdString("transport_liberty");
        Transform = Transform.Identity;
    }
}
