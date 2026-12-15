using System;
using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public static class GcsHandlers
{
    public static GcsHandler Require(GcsHandlerKind kind) =>
        GetHandler(kind) ?? throw new InvalidOperationException("No comm handler has this kind.");

    public static GcsHandler? GetHandler(GcsHandlerKind kind)
    {
        Dictionary<GcsHandlerKind, GcsHandler> handlers = ContentModule.Current._gcsHandlersByKind;
        if (handlers.TryGetValue(kind, out GcsHandler? existing))
        {
            return existing;
        }

        GcsHandler handler;
        switch (kind)
        {
            case GcsHandlerKind.Phantom:
                handler = new GcsPhantomHandler();
                break;

            case GcsHandlerKind.Combat:
                handler = new GcsCombatHandler();
                break;

            case GcsHandlerKind.Chatter:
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

    internal static bool IsGroupInCombat(NpcShip npc)
    {
        List<NpcDirectives> group = NpcGroups.CollectFollowers(npc.GetLeaderId());
        foreach (NpcDirectives ship in group)
        {
            if (ship.IsInCombat())
            {
                return true;
            }
        }
        return false;
    }

    internal static void HandleCombatEvent(SystemInfo? system, GcsEventKind kind, ObjectId sender, ObjectId receiver)
    {
        GcsSettings.AddHistory(kind, sender, receiver);

        GcsCombatEvent @event = new(system, kind);
        @event.Sender = sender;
        @event.Receiver = receiver;
        ContentModule.Current._gcsManager.Handle(@event);
    }
}
