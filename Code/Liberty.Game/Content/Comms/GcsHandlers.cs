using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public static class GcsHandlers
{
    public static GcsHandler? GetHandler(int kind)
    {
        Dictionary<int, GcsHandler> handlers = ContentModule.Current._gcsHandlersByKind;
        if (handlers.TryGetValue(kind, out GcsHandler? existing))
        {
            return existing;
        }

        GcsHandler handler;
        switch (kind)
        {
            case 0:
                handler = new GcsPhantomHandler();
                break;

            case 1:
                handler = new GcsCombatHandler();
                break;

            case 2:
                handler = new GcsChatterHandler();
                break;

            default:
                return null;
        }

        handlers[kind] = handler;
        return handler;
    }

    internal const float PhantomRadius = 2500.0f;

    internal const int HailSeconds = 30;

    internal const float ChatterDistanceSquared = (float)(2500.0f * 2500.0f);

    internal const float ChatterChance = (float)(1.0f / 120.0f);

    internal const float ChatterRumorChance = (float)(1.0f / 30.0f);

    internal const float ChatterWingChance = 0.2f;

    internal const uint HailTimer = 1;

    internal static bool IsGroupInCombat(NpcShip? npc)
    {
        List<NpcDirectives?> group = NpcGroups.CollectFollowers(npc.GetLeaderId());
        foreach (NpcDirectives? ship in group)
        {
            if (ship.IsInCombat())
            {
                return true;
            }
        }
        return false;
    }

    internal static void HandleCombatEvent(SystemInfo? system, int kind, uint sender, uint receiver)
    {
        GcsSettings.AddHistory(kind, sender, receiver);

        GcsCombatEvent @event = new(system, kind);
        @event.Sender = sender;
        @event.Receiver = receiver;
        ContentModule.Current._gcsManager.Handle(@event);
    }
}
