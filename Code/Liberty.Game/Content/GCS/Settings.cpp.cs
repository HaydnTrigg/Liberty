
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Settings_cpp;

public static partial class Globals
{

    public static void SetGcsDisabled(bool disabled)
    {
        ContentModule.Current.s_gcs_enabled = !disabled;
    }

    public static bool IsGcsDisabled()
    {
        return !ContentModule.Current.s_gcs_enabled;
    }

    public static void SetGcsDefaultInterval(double interval)
    {
        ContentModule.Current.s_gcs_default_interval = interval;
    }

    public static void SetGcsInterval(int kind, float interval)
    {
        ContentModule.Current.s_intervals.TryAdd(kind, interval);
    }

    public static void SetGcsChance(int kind, float chance)
    {
        ContentModule.Current.s_chances.TryAdd(kind, chance);
    }

    public static void AddGcsSenderKind(int kind)
    {
        ContentModule.Current.s_sender_kinds.Add(kind);
    }

    public static void AddGcsReceiverKind(int kind)
    {
        ContentModule.Current.s_receiver_kinds.Add(kind);
    }

    public static void AddGcsHistory(int kind, uint sender, uint receiver)
    {
        GcsHistoryEntry entry = new();
        entry.time = (float)Globals.GetGameTime();
        entry.position = new Vector(-0.1f, -0.1f, -0.1f);

        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(sender != 0 ? sender : receiver, ref entry.position, ref orientation);

        List<GcsHistoryEntry> list = GetGcsHistory(kind);
        if (list.Count == HISTORY_LENGTH)
        {
            list.RemoveAt(list.Count - 1);
        }
        list.Insert(0, entry);
    }

    public static bool CanSendGcsLine(int kind, SystemInfo? system, uint sender, uint receiver)
    {
        ContentModule module = ContentModule.Current;
        if (!module.s_gcs_enabled)
        {
            return false;
        }

        NpcShip? ship = system.find_npc_ship(sender);
        if (ship != null && !ship.is_space_pop() && !module.s_sender_kinds.Contains(kind))
        {
            return false;
        }

        ship = system.find_npc_ship(receiver);
        if (ship != null && !ship.is_space_pop() && !module.s_receiver_kinds.Contains(kind))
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
        if (!Pub.SpaceObj.GetLocation(sender != 0 ? sender : receiver, ref position, ref orientation))
        {
            return false;
        }

        foreach (GcsHistoryEntry entry in GetGcsHistory(kind))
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
        public float time;
        public Vector position;
    }

    internal const int HISTORY_LENGTH = 10;
    internal const float HISTORY_RANGE_SQUARED = 1.0e8f;

    internal static List<GcsHistoryEntry> GetGcsHistory(int kind)
    {
        Dictionary<int, List<GcsHistoryEntry>> history = ContentModule.Current.s_history;
        if (!history.TryGetValue(kind, out List<GcsHistoryEntry>? list))
        {
            list = new List<GcsHistoryEntry>();
            history.Add(kind, list);
        }
        return list;
    }

    internal static float GetGcsInterval(int kind)
    {
        ContentModule module = ContentModule.Current;
        return module.s_intervals.TryGetValue(kind, out float interval) ? interval : (float)module.s_gcs_default_interval;
    }

    internal static float GetGcsChance(int kind)
    {
        return ContentModule.Current.s_chances.GetValueOrDefault(kind, 1.0f);
    }
}

public sealed partial class ContentModule
{
    internal bool s_gcs_enabled = true;
    internal double s_gcs_default_interval = 12.0;
    internal readonly Dictionary<int, List<GcsHistoryEntry>> s_history = new();
    internal readonly Dictionary<int, float> s_intervals = new();
    internal readonly Dictionary<int, float> s_chances = new();
    internal readonly HashSet<int> s_receiver_kinds = new();
    internal readonly HashSet<int> s_sender_kinds = new();
}
