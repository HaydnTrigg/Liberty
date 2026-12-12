using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.Encounters;

public class BattleShipSpawner : EncounterSpawner
{
    public EncounterShipGroups Groups = new();
    public Vector Position;

    protected override void Destruct()
    {
        foreach (EncounterShipGroup group in Groups)
        {
            foreach (EncounterShipSpawn ship in group.Ships)
            {
                ship.Delete();
            }
        }
        base.Destruct();
    }

    public override bool TestRule(bool forSpeaker, EncounterCommLine? rule, EncounterGroup? group, ContentPlayer? player)
    {
        if (forSpeaker)
        {
            return base.TestRule(true, rule, group, player);
        }
        if (rule!.Audience != EncounterCommReceiver.PlayersInRange && rule.Audience != EncounterCommReceiver.PlayersOutOfRange)
        {
            return base.TestRule(false, rule, group, player);
        }
        if (player == null)
        {
            return base.TestRule(true, rule, group, null);
        }

        bool inRange = rule.Audience == EncounterCommReceiver.PlayersInRange;
        List<ContentPlayer?> players = group!.Mission!.GetPlayers();
        rule.Clients.EnsureCapacity(players.Count);

        Vector position = player.GetShip()!.GetPosition();
        foreach (ContentPlayer? otherPlayer in players)
        {
            if (otherPlayer!.GetShip() == null)
            {
                continue;
            }
            float distance = (otherPlayer.GetShip()!.GetPosition() - position).MagnitudeSquared();
            if (inRange ? distance < BattleEncounter.CommRangeSquared : distance > BattleEncounter.CommRangeSquared)
            {
                rule.Clients.Add(otherPlayer.GetClient());
            }
        }
        return true;
    }
}
