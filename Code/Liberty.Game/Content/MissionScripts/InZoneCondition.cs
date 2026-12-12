using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class InZoneCondition : TriggerCondition
{
    public InZoneCondition(MissionBase? mission) : base(mission)
    {
        Inside = true;
        ZoneType = ZoneProperties.None;
        ObjectId = 0;
    }

    public bool Inside;

    public ZoneProperties ZoneType;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint ObjectId;

    public override void Read(IniFileReader ini)
    {
        Inside = ini.GetValueBool(0);
        Object = ini.GetValueString(1);

        if (!ini.IsValueEmpty(2))
        {
            if (string.Equals(ini.GetValueString(2), "OBJECT_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Density;
            }
            else if (string.Equals(ini.GetValueString(2), "EXCLUSION_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Exclusion;
            }
            else if (string.Equals(ini.GetValueString(2), "NEBULA_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Nebula;
            }
            else if (string.Equals(ini.GetValueString(2), "DUST_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Spacedust;
            }
        }
    }

    public override void Activate()
    {
        ObjectId = Mission.FindObjectId(Object);
    }

    public override bool Test(int @event, object? data)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null || Mission.OwnerPlayer.Ship == null)
        {
            return false;
        }

        ObjectId = Mission.FindShipId(Object);
        if (NicknameId.IsNull(ObjectId))
        {
            return false;
        }

        SystemInfo? info = Mission.OwnerPlayer.GetSystem();
        if (info == null)
        {
            return false;
        }

        Vector location = default;
        Matrix3 orientation = default;

        if (!SpaceObjects.GetLocation(ObjectId, ref location, ref orientation))
        {
            return false;
        }

        global::System.Span<uint> zones = stackalloc uint[8];
        uint count = 0;

        StarSystems.InZones(info.GetId(), location, 0.0f, zones, 8, ref count);

        bool inZone = false;

        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            ZoneProperties properties = ZoneProperties.None;

            Zones.GetProperties(zones[(int)zoneIndex], ref properties);
            if ((properties & ZoneType) != 0)
            {
                inZone = true;
            }
        }

        return inZone == Inside || (!Inside && ZoneType == ZoneProperties.None);
    }
}
