using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class InZoneCondition : TriggerCondition
{
    public InZoneCondition(MissionBase mission) : base(mission)
    {
        Inside = true;
    }

    public bool Inside;

    public ZoneProperties ZoneType;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ObjectId;

    public override void Read(IniReader ini)
    {
        Inside = ini.GetBool(0);
        Object = ini.GetString(1);

        if (!ini.IsEmpty(2))
        {
            if (string.Equals(ini.GetString(2), "OBJECT_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Density;
            }
            else if (string.Equals(ini.GetString(2), "EXCLUSION_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Exclusion;
            }
            else if (string.Equals(ini.GetString(2), "NEBULA_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Nebula;
            }
            else if (string.Equals(ini.GetString(2), "DUST_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                ZoneType = ZoneProperties.Spacedust;
            }
        }
    }

    public override void Activate()
    {
        ObjectId = Mission.FindObjectId(Object);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null || Mission.RequiredOwnerPlayer.Ship == null)
        {
            return false;
        }

        ObjectId = Mission.FindShipId(Object);
        if (!ObjectId.IsValid)
        {
            return false;
        }

        SystemInfo? info = Mission.RequiredOwnerPlayer.GetSystem();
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

        const int MaxZones = 8;
        Span<uint> zones = stackalloc uint[MaxZones];
        uint count = 0;

        StarSystems.InZones(info.GetId(), location, 0.0f, zones, MaxZones, ref count);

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
