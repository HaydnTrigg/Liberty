using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content;

public class PlayerFarTrigger : StateTrigger
{
    public Vector Position;

    public float RadiusSquared;

    public uint System;

    public List<ContentPlayer?>? Players;

    public PlayerFarTrigger(uint id, uint receiver, uint system, in Vector position, float radius, List<ContentPlayer?>? players) : base(id, receiver, true, 1.0f)
    {
        this.Position = position;
        RadiusSquared = radius * radius;
        this.System = system;
        this.Players = players;
    }

    public override void OnWait(StateMachineEvent? @event, int state)
    {
        if (state != (int)TriggerState.TriggerWait || !IsHeartbeat(@event))
        {
            return;
        }

        ContentPlayer? last = null;
        foreach (ContentPlayer? player in Players!)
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
            SetObject(last.GetShipId());
        }
        SetState((int)TriggerState.TriggerFire);
    }
}
