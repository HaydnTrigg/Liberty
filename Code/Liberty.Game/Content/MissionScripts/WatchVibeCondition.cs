using System;
using Liberty.Game.Content.Missions;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class WatchVibeCondition : TriggerCondition
{
    public int Comparison;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint ObjectId;

    public uint OtherObjectId;

    public float Value;

    public WatchVibeCondition(MissionBase? mission) : base(mission)
    {
        Comparison = 0;
        Object = "";
        OtherObject = "";
        ObjectId = 0;
        OtherObjectId = 0;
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
                Comparison = 0;
            }
            else if (string.Equals(ini.GetValueString(3), "gt", StringComparison.OrdinalIgnoreCase))
            {
                Comparison = 1;
            }
            else if (string.Equals(ini.GetValueString(3), "eq", StringComparison.OrdinalIgnoreCase))
            {
                Comparison = 2;
            }
        }
    }

    public override void Activate()
    {
        ObjectId = Mission.FindObjectId(Object);
        OtherObjectId = Mission.FindObjectId(OtherObject);
    }

    public override bool Test(int @event, object? data)
    {
        if (NicknameId.IsNull(ObjectId))
        {
            ObjectId = Mission.FindObjectId(Object);
        }
        if (NicknameId.IsNull(OtherObjectId))
        {
            OtherObjectId = Mission.FindObjectId(OtherObject);
        }

        if (NicknameId.IsNull(ObjectId) || NicknameId.IsNull(OtherObjectId))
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
            case 0:
                return attitude <= Value;

            case 1:
                return attitude >= Value;

            case 2:
                return attitude == Value;
        }
        return false;
    }
}
