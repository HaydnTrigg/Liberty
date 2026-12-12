using System;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class CompareToPlaneCondition : TriggerCondition
{
    public CompareToPlaneCondition(MissionBase? mission) : base(mission)
    {
        Object = "";
        Outside = false;
        ObjectId = 0;
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Vector PlaneNormal;

    public float PlaneOffset;

    public bool Outside;

    public uint ObjectId;

    public override void Read(IniFileReader ini)
    {
        if (string.Equals("inside", ini.GetValueString(0), StringComparison.OrdinalIgnoreCase))
        {
            Outside = false;
        }
        else if (string.Equals("outside", ini.GetValueString(0), StringComparison.OrdinalIgnoreCase))
        {
            Outside = true;
        }

        Object = ini.GetValueString(1);
        PlaneNormal.X = ini.GetValueFloat(2);
        PlaneNormal.Y = ini.GetValueFloat(3);
        PlaneNormal.Z = ini.GetValueFloat(4);
        PlaneOffset = ini.GetValueFloat(5);
    }

    public override void Activate()
    {
        ObjectId = Mission.FindShipId(Object);
    }

    public override bool Test(int @event, object? data)
    {
        if (!TriggerCondition.IsInSpace(Mission))
        {
            return false;
        }

        if (NicknameId.IsNull(ObjectId))
        {
            ObjectId = Mission.FindShipId(Object);
        }

        Vector location = default;
        Matrix3 orientation = default;

        if (!NicknameId.IsNull(ObjectId) && SpaceObjects.GetLocation(ObjectId, ref location, ref orientation))
        {
            float distance = Vector.Dot(PlaneNormal, location) + PlaneOffset;

            return (distance < 0.0f && !Outside) || (distance > 0.0f && Outside);
        }
        return false;
    }
}
