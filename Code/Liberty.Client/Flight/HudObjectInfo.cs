using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public static class HudObjectInfo
{
    public static void GetShieldPoints(EquippedObject? @object, out float capacity, out float strength, out bool active)
    {
        capacity = 0.0f;
        strength = 0.0f;
        active = false;
        if (@object!.GetId() == NoShieldsId())
            return;

        EquipTraverser traverser = new EquipTraverser(EquipType.Shield);
        for (Equip? equipment = @object.EquipManager.Traverse(traverser); equipment != null;
            equipment = @object.EquipManager.Traverse(traverser))
        {
            ShieldEquip? shield = ShieldEquip.Cast(equipment);
            if (shield == null)
                continue;

            float max = shield.GetMaxHitPoints();
            float offline = (float)FloatToInt(shield.GetOfflineThreshold() * max);
            float points = max - offline;
            if (points < 0.0f)
                points = 0.0f;
            capacity += points;
            if (shield.IsActive())
                active = true;
            if (shield.IsFunctioning())
            {
                points = shield.GetHitPoints() - offline;
                if (points < 0.0f)
                    points = 0.0f;
                strength += points;
            }
        }
    }

    public static bool IsUnvisitedSolar(SimpleObject? @object)
    {
        ClientGameObject? client = ObjectDatabase.FindById(@object!.GetId(), (int)ObjectKind.Any);
        if (client != null)
        {
            ObjectType type = ObjectType.None;
            client.QueryObjectType(ref type);
            if ((type & (ObjectType.Solars | ObjectType.Ships | ObjectType.Loot)) != 0 && ((ClientSimple)client).Listed)
                return false;
        }
        Solar? solar = Solar.Cast((GameObject?)@object);
        if (solar != null)
        {
            VisitFlags visit = solar.GetVisitValue();
            VisitFlags state = VisitFlags.None;
            Player.GetVisitedState(@object.GetId(), ref state);
            if (((state | visit) & VisitFlags.Seen) == 0)
                return true;
        }
        return false;
    }

    public static VisitFlags GetVisitFlags(SimpleObject? @object)
    {
        Solar? solar = Solar.Cast((GameObject?)@object);
        if (solar != null)
        {
            VisitFlags visit = solar.GetVisitValue();
            VisitFlags state = VisitFlags.None;
            Player.GetVisitedState(solar.GetId(), ref state);
            return state | visit;
        }
        return VisitFlags.Seen;
    }

    public static uint GetTypeName(SimpleObject? @object)
    {
        ObjectType type = @object!.GetObjectType();
        if ((type & ObjectType.Moon) != 0)
            return IdsTypeMoon;
        if ((type & ObjectType.Planet) != 0)
            return IdsTypePlanet;
        if ((type & ObjectType.Sun) != 0)
            return IdsTypeSun;
        if ((type & (ObjectType.Satellite | ObjectType.MissionSatellite)) != 0)
            return IdsTypeSatellite;
        if ((type & ObjectType.JumpGate) != 0)
            return IdsTypeJumpGate;
        if ((type & ObjectType.TradelaneRing) != 0)
            return IdsTypeTradelaneRing;
        if ((type & ObjectType.Station) != 0)
            return IdsTypeStation;
        return IdsTypeOther;
    }

    internal const uint IdsTypeMoon = 1184;
    internal const uint IdsTypePlanet = 1185;
    internal const uint IdsTypeSun = 1186;
    internal const uint IdsTypeSatellite = 1187;
    internal const uint IdsTypeJumpGate = 1188;
    internal const uint IdsTypeTradelaneRing = 1189;
    internal const uint IdsTypeStation = 1190;
    internal const uint IdsTypeOther = 1191;

    internal static uint s_noShieldsId;
    internal static bool s_noShieldsIdMade;

    internal static uint NoShieldsId()
    {
        if (!s_noShieldsIdMade)
        {
            s_noShieldsId = NicknameId.Create("Ku07_02");
            s_noShieldsIdMade = true;
        }
        return s_noShieldsId;
    }
}
