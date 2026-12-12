using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsChatterHandler : GcsHandler
{
    public override void Handle(int message, object? data)
    {
        if (message != (int)ControllerMessage.Heartbeat)
        {
            return;
        }

        VectorSet<ContentPlayer?> talked = new();
        foreach (KeyValuePair<uint, ContentPlayer?> playerEntry in ContentModule.Current._players)
        {
            ContentPlayer? player = playerEntry.Value;
            if (!player.HasShip() || talked.Contains(player) || !GameRandom.Chance(GcsHandlers.ChatterChance))
            {
                continue;
            }

            PlayerShip? ship = player.GetShip();
            if (!GcsSettings.CanSendLine(25, ship.GetSystem(), 0, ship.GetId()))
            {
                continue;
            }

            SystemInfo? system = ship.GetSystem();
            List<NpcShip?> candidates = new();
            foreach (NpcShip? npc in system.Ships)
            {
                if (npc.IsSpacePop() && !NpcDirectives.IsFollower(npc) && !npc.IsInCombat())
                {
                    candidates.Add(npc);
                }
            }

            NpcShip? partner = null;
            Vector position = ship.GetPosition();
            while (partner == null && candidates.Count > 0)
            {
                int candidateIndex = GameRandom.Index(candidates.Count);
                Vector npcPosition = candidates[candidateIndex].GetPosition();
                if ((position - npcPosition).MagnitudeSquared() < GcsHandlers.ChatterDistanceSquared && !GcsHandlers.IsGroupInCombat(candidates[candidateIndex]))
                {
                    partner = candidates[candidateIndex];
                    foreach (KeyValuePair<uint, ContentPlayer?> other in ContentModule.Current._players)
                    {
                        if (!talked.Contains(other.Value) && other.Value.HasShip() &&
                            (other.Value.GetShip().GetPosition() - npcPosition).MagnitudeSquared() < GcsHandlers.ChatterDistanceSquared)
                        {
                            talked.AddUnique(other.Value);
                        }
                    }
                }
                else
                {
                    candidates.RemoveAt(candidateIndex);
                }
            }

            if (partner == null)
            {
                continue;
            }

            GcsSettings.AddHistory(25, partner.GetId(), ship.GetId());

            GcsChatterEvent @event = new(system, partner);
            if (GameRandom.Chance(GcsHandlers.ChatterRumorChance))
            {
                @event.Topic = 2;
            }
            else if (GameRandom.Chance(GcsHandlers.ChatterWingChance))
            {
                @event.Topic = 1;
            }
            else
            {
                @event.Topic = 0;
            }
            ContentModule.Current._gcsManager.Handle(@event);
        }
    }
}
