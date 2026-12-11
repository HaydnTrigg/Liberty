
namespace Liberty.Client;
using static Liberty.Client.HUD_Warnings_cpp;

public static partial class Globals
{
    public static void HUD_Warnings_Update(float dt)
    {
        warnings.update(dt);
    }

    public static bool HUD_Warnings_InRadiation()
    {
        return inRadiation;
    }
}

internal static partial class HUD_Warnings_cpp
{
    internal const float WARNING_INTERVAL = 2.0f;
    internal const float ZONE_RADIUS = 25.0f;
    internal const float ANOMALY_RANGE_SQUARED = (float)(2000.0f * 2000.0f);
    internal static readonly uint ANOMALY_DETECTED = CreateID("anomaly_detected");
    internal static readonly uint DANGER = CreateID("danger");
    internal static readonly uint RADIATION_DAMAGE_DETECTED = CreateID("radiation_damage_detected");
    internal static readonly uint MINES_DETECTED = CreateID("mines_detected");
    internal static readonly uint VOLATILE_GASES_DETECTED = CreateID("volatile_gases_detected");
    internal static readonly uint WARNING = CreateID("warning");
    internal static readonly uint SENSOR_EFFICIENCY_REDUCED = CreateID("sensor_efficiency_reduced");
    internal static readonly uint INCREASED_DRAG_DETECTED = CreateID("increased_drag_detected");
    internal static bool inRadiation = false;

    public partial class HUDWarnings
    {
        public void reset()
        {
            @object = 0;
            flags = ZoneProperties.NONE;
            time = WARNING_INTERVAL;
        }

        public bool entered(ZoneProperties zoneFlags, ZoneProperties hazardFlag)
        {
            return (zoneFlags & hazardFlag) != 0 && (flags & hazardFlag) == 0;
        }

        public uint @object = 0;
        public ZoneProperties flags = ZoneProperties.NONE;
        public float time = WARNING_INTERVAL;
    }

    internal static HUDWarnings warnings = new();

    public partial class HUDWarnings
    {
        public void update(float dt)
        {
            GameObject? player = Space_GetPlayer();
            if (player == null || player.is_vanished() || CSimple.cast(player)!.get_hit_pts() == 0.0f)
            {
                reset();
                inRadiation = false;
                return;
            }

            ref readonly Vector position = ref player.get_position();
            CShip? ship = CShip.cast(player);

            bool close = false;
            CEScanner? scanner = (CEScanner?)ship!.equipManager.FindFirst(EquipType.SCANNER);
            if (scanner != null)
            {
                ScanList list = scanner.scanList;
                for (int i = 0; i < list.count; i++)
                {
                    IObjRW? other = list.list[i].get();
                    if (other == null)
                        continue;
                    ObjectType type = OBJ_NONE;
                    if (other.get_type(ref type) != 0 || type != OBJ_JUMP_HOLE)
                        continue;
                    Vector offset = other.get_position() - position;
                    if (offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z < ANOMALY_RANGE_SQUARED)
                    {
                        close = true;
                        uint id = other.get_id();
                        if (@object != id)
                        {
                            @object = id;
                            Messaging_Say(ANOMALY_DETECTED);
                        }
                    }
                }
            }
            if (!close)
                @object = 0;

            if (ship.is_using_tradelane())
                return;

            time += dt;
            if (time < WARNING_INTERVAL)
                return;

            Universe.ISystem? system = clientObjDB!.get_system();
            Geometry.Sphere sphere = new Geometry.Sphere();
            sphere.center = position;
            sphere.radius = ZONE_RADIUS;
            ZoneProperties zoneFlags = system!.get_zone_properties(sphere);
            if (zoneFlags != flags)
            {
                if ((zoneFlags & ZoneProperties.DAMAGE) != 0)
                {
                    if (ship != null && ship.atmosphereSolar == null)
                        inRadiation = true;
                }
                else
                    inRadiation = false;

                if (entered(zoneFlags, ZoneProperties.DAMAGE))
                {
                    if (ship != null && ship.atmosphereSolar == null)
                    {
                        Messaging_Say(DANGER);
                        Messaging_Say(RADIATION_DAMAGE_DETECTED);
                    }
                }
                else if (entered(zoneFlags, ZoneProperties.MINES))
                {
                    Messaging_Say(DANGER);
                    Messaging_Say(MINES_DETECTED);
                }
                else if (entered(zoneFlags, ZoneProperties.VOLATILE_GASES))
                {
                    Messaging_Say(DANGER);
                    Messaging_Say(VOLATILE_GASES_DETECTED);
                }
                else if (entered(zoneFlags, ZoneProperties.INTERFERENCE))
                {
                    Messaging_Say(WARNING);
                    Messaging_Say(SENSOR_EFFICIENCY_REDUCED);
                }
                else if (entered(zoneFlags, ZoneProperties.DRAG))
                {
                    Messaging_Say(WARNING);
                    Messaging_Say(INCREASED_DRAG_DETECTED);
                }
            }
            flags = zoneFlags;
            time = 0.0f;
        }
    }
}
