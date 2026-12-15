using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public static class HudObjectInfo
{
    public static void GetShieldPoints(EquippedObject @object, out float capacity, out float strength, out bool active)
    {
        capacity = 0.0f;
        strength = 0.0f;
        active = false;
        if (@object.GetId() == NoShieldsId())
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

    public static bool IsUnvisitedSolar(SimpleObject @object)
    {
        ClientGameObject? client = ObjectDatabase.FindById(@object.GetId(), ObjectKind.Any);
        if (client != null)
        {
            ObjectType type = ObjectType.None;
            client.QueryObjectType(ref type);
            if ((type.IsSolar || type.IsShip || type == ObjectType.Loot) && ((ClientSimple)client).Listed)
                return false;
        }
        Solar? solar = Solar.Cast((GameObject?)@object);
        if (solar != null)
        {
            VisitState visit = solar.GetVisitValue();
            VisitState state = default;
            Player.GetVisitedState(@object.GetId().Value, ref state);
            if (!state.HasFlag(VisitState.Seen) && !visit.HasFlag(VisitState.Seen))
                return true;
        }
        return false;
    }

    public static VisitState GetVisitState(SimpleObject? @object)
    {
        Solar? solar = Solar.Cast((GameObject?)@object);
        if (solar != null)
        {
            VisitState visit = solar.GetVisitValue();
            VisitState state = default;
            Player.GetVisitedState(solar.GetId().Value, ref state);
            return state | visit;
        }
        return VisitState.Seen;
    }

    public static StringId GetTypeName(SimpleObject @object)
    {
        return @object.GetObjectType() switch
        {
            ObjectType.Moon => IdsTypeMoon,
            ObjectType.Planet => IdsTypePlanet,
            ObjectType.Sun => IdsTypeSun,
            ObjectType.Satellite or ObjectType.MissionSatellite => IdsTypeSatellite,
            ObjectType.JumpGate => IdsTypeJumpGate,
            ObjectType.TradelaneRing => IdsTypeTradelaneRing,
            ObjectType.Station => IdsTypeStation,
            _ => IdsTypeOther,
        };
    }

    internal const StringId IdsTypeMoon = (StringId)1184;
    internal const StringId IdsTypePlanet = (StringId)1185;
    internal const StringId IdsTypeSun = (StringId)1186;
    internal const StringId IdsTypeSatellite = (StringId)1187;
    internal const StringId IdsTypeJumpGate = (StringId)1188;
    internal const StringId IdsTypeTradelaneRing = (StringId)1189;
    internal const StringId IdsTypeStation = (StringId)1190;
    internal const StringId IdsTypeOther = (StringId)1191;

    internal static ObjectId s_noShieldsId;
    internal static bool s_noShieldsIdMade;

    internal static ObjectId NoShieldsId()
    {
        if (!s_noShieldsIdMade)
        {
            s_noShieldsId = ObjectId.FromNickname("Ku07_02");
            s_noShieldsIdMade = true;
        }
        return s_noShieldsId;
    }
}
