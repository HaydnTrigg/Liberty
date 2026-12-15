using System;
using Liberty.Game.Content.Missions;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class WatchVibeCondition : TriggerCondition
{
    public AttitudeComparison Comparison;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ObjectId;

    public ObjectId OtherObjectId;

    public float Value;

    public WatchVibeCondition(MissionBase mission) : base(mission)
    {
        Comparison = AttitudeComparison.AtMost;
        Object = "";
        OtherObject = "";
        ObjectId = ObjectId.None;
        OtherObjectId = ObjectId.None;
        Value = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        OtherObject = ini.GetValueString(1);

        if (MissionObjective.StartsLikeNumber(ini.GetValueString(2)))
        {
            Value = ini.GetValueFloat(2);
        }
        else
        {
            Value = Mission.GetReputationValue(NameLimits.Cut(ini.GetIndexedValue(2), NameLimits.LongName));
        }

        if (!ini.IsValueEmpty(3))
        {
            if (string.Equals(ini.GetValueString(3), "lt", StringComparison.OrdinalIgnoreCase))
            {
                Comparison = AttitudeComparison.AtMost;
            }
            else if (string.Equals(ini.GetValueString(3), "gt", StringComparison.OrdinalIgnoreCase))
            {
                Comparison = AttitudeComparison.AtLeast;
            }
            else if (string.Equals(ini.GetValueString(3), "eq", StringComparison.OrdinalIgnoreCase))
            {
                Comparison = AttitudeComparison.Exactly;
            }
        }
    }

    public override void Activate()
    {
        ObjectId = Mission.FindObjectId(Object);
        OtherObjectId = Mission.FindObjectId(OtherObject);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (!ObjectId.IsValid)
        {
            ObjectId = Mission.FindObjectId(Object);
        }
        if (!OtherObjectId.IsValid)
        {
            OtherObjectId = Mission.FindObjectId(OtherObject);
        }

        if (!ObjectId.IsValid || !OtherObjectId.IsValid)
        {
            return false;
        }

        int reputation = 0;
        int otherReputation = 0;
        float attitude = 0.0f;

        SpaceObjects.GetReputation(ObjectId, ref reputation);
        SpaceObjects.GetReputation(OtherObjectId, ref otherReputation);
        Reputations.GetAttitude(reputation, otherReputation, ref attitude);

        switch (Comparison)
        {
            case AttitudeComparison.AtMost:
                return attitude <= Value;

            case AttitudeComparison.AtLeast:
                return attitude >= Value;

            case AttitudeComparison.Exactly:
                return attitude == Value;
        }
        return false;
    }
}
