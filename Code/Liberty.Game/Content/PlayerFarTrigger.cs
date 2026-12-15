using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Players;
using System.Collections.Generic;

namespace Liberty.Game.Content;

public class PlayerFarTrigger : StateTrigger
{
    public Vector Position;

    public float RadiusSquared;

    public SystemId System;

    public List<ContentPlayer> Players;

    public PlayerFarTrigger(BattleTrigger id, uint receiver, SystemId system, in Vector position, float radius, List<ContentPlayer> players) : base(id, receiver, true, 1.0f)
    {
        this.Position = position;
        RadiusSquared = radius * radius;
        this.System = system;
        this.Players = players;
    }

    public override void OnWait(StateMachineEvent @event, TriggerState state)
    {
        if (state != TriggerState.TriggerWait || !IsHeartbeat(@event))
        {
            return;
        }

        ContentPlayer? last = null;
        foreach (ContentPlayer player in Players)
        {
            float distanceSquared = 0.0f;
            if (!GetPlayerDistance(player, System, Position, ref distanceSquared))
            {
                continue;
            }
            if (distanceSquared <= RadiusSquared)
            {
                return;
            }
            if (distanceSquared < 1.0e10f)
            {
                last = player;
            }
        }

        if (last != null)
        {
            Ship = last.GetShipId();
        }
        SetState(TriggerState.TriggerFire);
    }
}
