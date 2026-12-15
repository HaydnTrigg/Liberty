using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

internal static class HudWarnings
{
    internal const float WarningInterval = 2.0f;
    internal const float ZoneRadius = 25.0f;
    internal const float AnomalyRangeSquared = (float)(2000.0f * 2000.0f);
    internal static readonly uint s_anomalyDetected = NicknameId.Create("anomaly_detected");
    internal static readonly uint s_danger = NicknameId.Create("danger");
    internal static readonly uint s_radiationDamageDetected = NicknameId.Create("radiation_damage_detected");
    internal static readonly uint s_minesDetected = NicknameId.Create("mines_detected");
    internal static readonly uint s_volatileGasesDetected = NicknameId.Create("volatile_gases_detected");
    internal static readonly uint s_warning = NicknameId.Create("warning");
    internal static readonly uint s_sensorEfficiencyReduced = NicknameId.Create("sensor_efficiency_reduced");
    internal static readonly uint s_increasedDragDetected = NicknameId.Create("increased_drag_detected");
    internal static bool s_inRadiation = false;

    public class State
    {
        public void Reset()
        {
            AnomalyId = ObjectId.None;
            LastZoneFlags = ZoneProperties.None;
            TimeSinceZoneCheck = WarningInterval;
        }

        public bool Entered(ZoneProperties zoneFlags, ZoneProperties hazardFlag)
        {
            return (zoneFlags & hazardFlag) != 0 && (LastZoneFlags & hazardFlag) == 0;
        }

        public ObjectId AnomalyId = ObjectId.None;
        public ZoneProperties LastZoneFlags = ZoneProperties.None;
        public float TimeSinceZoneCheck = WarningInterval;

        public void Update(float deltaTime)
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player == null || player.IsVanished() || ((SimpleObject)player.RequiredCommonObject).GetHitPoints() == 0.0f)
            {
                Reset();
                s_inRadiation = false;
                return;
            }

            ref readonly Vector position = ref player.GetPosition();
            Ship ship = (Ship)player.RequiredCommonObject;

            bool close = false;
            ScannerEquip? scanner = (ScannerEquip?)ship.EquipManager.FindFirst(EquipType.Scanner);
            if (scanner != null)
            {
                ScanList list = scanner.ScanList;
                for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
                {
                    SpaceObject? other = list.Objects[entryIndex].Get();
                    if (other == null)
                        continue;
                    ObjectType type = ObjectType.None;
                    if (other.QueryObjectType(ref type) != ObjectResult.Ok || type != ObjectType.JumpHole)
                        continue;
                    Vector offset = other.GetPosition() - position;
                    if (offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z < AnomalyRangeSquared)
                    {
                        close = true;
                        ObjectId id = other.GetId();
                        if (AnomalyId != id)
                        {
                            AnomalyId = id;
                            Messaging.Say(s_anomalyDetected);
                        }
                    }
                }
            }
            if (!close)
                AnomalyId = ObjectId.None;

            if (ship.IsUsingTradelane())
                return;

            TimeSinceZoneCheck += deltaTime;
            if (TimeSinceZoneCheck < WarningInterval)
                return;

            Universe.StarSystem system = ObjectDatabase.Instance.RequiredSystem;
            Geometry.Sphere sphere = new Geometry.Sphere();
            sphere.Center = position;
            sphere.Radius = ZoneRadius;
            ZoneProperties zoneFlags = system.GetZoneProperties(sphere);
            if (zoneFlags != LastZoneFlags)
            {
                if ((zoneFlags & ZoneProperties.Damage) != 0)
                {
                    if (ship != null && ship.AtmosphereSolar == null)
                        s_inRadiation = true;
                }
                else
                    s_inRadiation = false;

                if (Entered(zoneFlags, ZoneProperties.Damage))
                {
                    if (ship != null && ship.AtmosphereSolar == null)
                    {
                        Messaging.Say(s_danger);
                        Messaging.Say(s_radiationDamageDetected);
                    }
                }
                else if (Entered(zoneFlags, ZoneProperties.Mines))
                {
                    Messaging.Say(s_danger);
                    Messaging.Say(s_minesDetected);
                }
                else if (Entered(zoneFlags, ZoneProperties.VolatileGases))
                {
                    Messaging.Say(s_danger);
                    Messaging.Say(s_volatileGasesDetected);
                }
                else if (Entered(zoneFlags, ZoneProperties.Interference))
                {
                    Messaging.Say(s_warning);
                    Messaging.Say(s_sensorEfficiencyReduced);
                }
                else if (Entered(zoneFlags, ZoneProperties.Drag))
                {
                    Messaging.Say(s_warning);
                    Messaging.Say(s_increasedDragDetected);
                }
            }
            LastZoneFlags = zoneFlags;
            TimeSinceZoneCheck = 0.0f;
        }
    }

    internal static State s_state = new();

    public static void Update(float deltaTime)
    {
        HudWarnings.s_state.Update(deltaTime);
    }

    public static bool InRadiation()
    {
        return HudWarnings.s_inRadiation;
    }
}
