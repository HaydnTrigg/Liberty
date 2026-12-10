
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Settings_cpp;

public static partial class Globals
{

    public static void SetGcsDisabled(bool disabled)
    {
        s_gcs_enabled = !disabled;
    }

    public static bool IsGcsDisabled()
    {
        return !s_gcs_enabled;
    }

    public static void SetGcsDefaultInterval(double interval)
    {
        s_gcs_default_interval = interval;
    }

    public static void SetGcsInterval(int kind, float interval)
    {
        s_intervals.insert(new StdPair<int, float>(kind, interval));
    }

    public static void SetGcsChance(int kind, float chance)
    {
        s_chances.insert(new StdPair<int, float>(kind, chance));
    }

    public static void AddGcsSenderKind(int kind)
    {
        s_sender_kinds.insert(new StdPair<int, bool>(kind, true));
    }

    public static void AddGcsReceiverKind(int kind)
    {
        s_receiver_kinds.insert(new StdPair<int, bool>(kind, true));
    }

    public static void AddGcsHistory(int kind, SystemInfo? system, uint sender, uint receiver)
    {
        GcsHistoryEntry entry = new();
        entry.time = (float)Globals.GetGameTime();
        entry.system = system;
        entry.position = new Vector(-0.1f, -0.1f, -0.1f);
        entry.sender = sender;
        entry.receiver = receiver;
        entry.unknown1C = -1;

        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(sender != 0 ? sender : receiver, ref entry.position, ref orientation);

        StdList<GcsHistoryEntry> list = s_history[kind];
        if (list.size() == HISTORY_LENGTH)
        {
            list.pop_back();
        }
        list.push_front(entry);
    }

    public static bool CanSendGcsLine(int kind, SystemInfo? system, uint sender, uint receiver)
    {
        if (!s_gcs_enabled)
        {
            return false;
        }

        NpcShip? ship = system.find_npc_ship(sender);
        if (ship != null && !ship.is_space_pop() && s_sender_kinds.find(kind) == s_sender_kinds.end())
        {
            return false;
        }

        ship = system.find_npc_ship(receiver);
        if (ship != null && !ship.is_space_pop() && s_receiver_kinds.find(kind) == s_receiver_kinds.end())
        {
            return false;
        }

        if (kind > 0 && kind <= 4)
        {
            ObjDistance? found = system.find_object(sender);
            if (found == null || (found is NpcDirectives npc ? npc.is_npc_ship() : ((NpcPersonality)found).is_in_combat()))
            {
                return false;
            }
            if (FindPlayerByShip(receiver) != null)
            {
                return true;
            }
        }

        double now = Globals.GetGameTime();
        Vector position = default;
        Matrix3 orientation = default;
        if (Pub.SpaceObj.GetLocation(sender != 0 ? sender : receiver, ref position, ref orientation) != 0)
        {
            return false;
        }

        StdList<GcsHistoryEntry> list = s_history[kind];
        foreach (GcsHistoryEntry entry in list)
        {
            if ((entry.position - position).MagnitudeSquared() < HISTORY_RANGE_SQUARED)
            {
                if (GetTimeDifference(now, entry.time) < GetGcsInterval(kind))
                {
                    return false;
                }
                return RandomChance(GetGcsChance(kind));
            }
        }
        return GetGcsInterval(kind) != -1.0 && RandomChance(GetGcsChance(kind));
    }
}

internal static partial class Settings_cpp
{
    public partial class GcsHistoryEntry
    {
        public SystemInfo? system;
        public float time;
        public Vector position;
        public uint sender;
        public uint receiver;
        public int unknown1C;
    }

    internal const int HISTORY_LENGTH = 10;
    internal const float HISTORY_RANGE_SQUARED = 1.0e8f;
    internal static bool s_gcs_enabled = true;
    internal static double s_gcs_default_interval = 12.0;
    internal static StdMap<int, StdList<GcsHistoryEntry>> s_history = new(() => new StdList<GcsHistoryEntry>());
    internal static StdMap<int, float> s_intervals = new();
    internal static StdMap<int, float> s_chances = new();
    internal static StdMap<int, bool> s_receiver_kinds = new();
    internal static StdMap<int, bool> s_sender_kinds = new();

    internal static float GetGcsInterval(int kind)
    {
        StdMap<int, float>.Iterator it = s_intervals.find(kind);
        if (it != s_intervals.end())
        {
            return it.Value.second;
        }
        return (float)s_gcs_default_interval;
    }

    internal static float GetGcsChance(int kind)
    {
        StdMap<int, float>.Iterator it = s_chances.find(kind);
        if (it != s_chances.end())
        {
            return it.Value.second;
        }
        return 1.0f;
    }
}
