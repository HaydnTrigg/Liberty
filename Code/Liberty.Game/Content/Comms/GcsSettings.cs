using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public static class GcsSettings
{
    public static void SetDisabled(bool disabled)
    {
        ContentModule.Current._gcsEnabled = !disabled;
    }

    public static bool IsDisabled()
    {
        return !ContentModule.Current._gcsEnabled;
    }

    public static void SetDefaultInterval(double interval)
    {
        ContentModule.Current._gcsDefaultInterval = interval;
    }

    public static void SetInterval(GcsEventKind kind, float interval)
    {
        ContentModule.Current._gcsIntervals.TryAdd(kind, interval);
    }

    public static void SetChance(GcsEventKind kind, float chance)
    {
        ContentModule.Current._gcsChances.TryAdd(kind, chance);
    }

    public static void AddSenderKind(GcsEventKind kind)
    {
        ContentModule.Current._senderKinds.Add(kind);
    }

    public static void AddReceiverKind(GcsEventKind kind)
    {
        ContentModule.Current._receiverKinds.Add(kind);
    }

    public static void AddHistory(GcsEventKind kind, ObjectId sender, ObjectId receiver)
    {
        GcsHistoryEntry entry = new();
        entry.Time = (float)GameSupport.GetGameTime();
        entry.Position = new Vector(-0.1f, -0.1f, -0.1f);

        Matrix3 orientation = default;
        SpaceObjects.GetLocation((sender != ObjectId.None ? sender : receiver), ref entry.Position, ref orientation);

        List<GcsHistoryEntry> entries = GetHistory(kind);
        if (entries.Count == HistoryLength)
        {
            entries.RemoveAt(entries.Count - 1);
        }
        entries.Insert(0, entry);
    }

    public static bool CanSendLine(GcsEventKind kind, SystemInfo? system, ObjectId sender, ObjectId receiver)
    {
        ContentModule module = ContentModule.Current;
        if (!module._gcsEnabled)
        {
            return false;
        }

        SystemInfo scene = system ?? throw new global::System.InvalidOperationException("The comm line has no system.");
        NpcShip? ship = scene.FindNpcShip(sender);
        if (ship != null && !ship.IsSpacePop() && !module._senderKinds.Contains(kind))
        {
            return false;
        }

        ship = scene.FindNpcShip(receiver);
        if (ship != null && !ship.IsSpacePop() && !module._receiverKinds.Contains(kind))
        {
            return false;
        }

        if (kind is >= GcsEventKind.StationHail and <= GcsEventKind.Launch)
        {
            ControlledObject? senderObject = scene.FindObject(sender);
            if (senderObject == null || (senderObject is NpcDirectives npc ? npc.IsNpcShip() : ((NpcPersonality)senderObject).IsInCombat()))
            {
                return false;
            }
            if (ContentPlayer.FindByShip(receiver) != null)
            {
                return true;
            }
        }

        double now = GameSupport.GetGameTime();
        Vector position = default;
        Matrix3 orientation = default;
        if (!SpaceObjects.GetLocation((sender != ObjectId.None ? sender : receiver), ref position, ref orientation))
        {
            return false;
        }

        foreach (GcsHistoryEntry entry in GetHistory(kind))
        {
            if ((entry.Position - position).MagnitudeSquared() < HistoryRangeSquared)
            {
                if (GameSupport.GetTimeDifference(now, entry.Time) < GetInterval(kind))
                {
                    return false;
                }
                return GameRandom.Chance(GetChance(kind));
            }
        }
        return GetInterval(kind) != -1.0 && GameRandom.Chance(GetChance(kind));
    }

    internal const int HistoryLength = 10;

    internal const float HistoryRangeSquared = 1.0e8f;

    internal static List<GcsHistoryEntry> GetHistory(GcsEventKind kind)
    {
        Dictionary<GcsEventKind, List<GcsHistoryEntry>> history = ContentModule.Current._gcsHistory;
        if (!history.TryGetValue(kind, out List<GcsHistoryEntry>? entries))
        {
            entries = new List<GcsHistoryEntry>();
            history.Add(kind, entries);
        }
        return entries;
    }

    internal static float GetInterval(GcsEventKind kind)
    {
        ContentModule module = ContentModule.Current;
        return module._gcsIntervals.TryGetValue(kind, out float interval) ? interval : (float)module._gcsDefaultInterval;
    }

    internal static float GetChance(GcsEventKind kind)
    {
        return ContentModule.Current._gcsChances.GetValueOrDefault(kind, 1.0f);
    }
}
