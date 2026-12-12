using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsCombatHandler : GcsHandler
{
    public override void Handle(int message, object? data)
    {
        switch (message)
        {
            case (int)ControllerMessage.Damage:
            {
                DamageMessage damage = (DamageMessage)data;
                int cause = (int)damage.Cause;
                if (!(damage.Damage > 0.0f) || cause < (int)DamageCause.Gun || (cause > (int)DamageCause.Missile && cause != (int)DamageCause.Mine))
                {
                    break;
                }

                SystemInfo? system = SystemInfo.Get(damage.System);
                ObjectType type = ObjectType.None;
                if (!SpaceObjects.GetType(damage.Object, ref type) ||
                    !GcsSettings.CanSendLine(6, system, damage.Inflictor, damage.Object))
                {
                    break;
                }

                float health = 0;
                SpaceObjects.GetRelativeHealth(damage.Object, ref health);
                if (health < 1.0f)
                {
                    GcsSettings.AddHistory(6, damage.Inflictor, damage.Object);

                    GcsCombatEvent @event = new(system, 6);
                    @event.Sender = damage.Inflictor;
                    @event.Receiver = damage.Object;
                    @event.Health = health;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case (int)ControllerMessage.DeathFuse:
            {
                DeathFuseMessage fuse = (DeathFuseMessage)data;
                SystemInfo? system = SystemInfo.Get(fuse.System);
                if (system.FindShip(fuse.Object) != null && GcsSettings.CanSendLine(7, system, 0, fuse.Object))
                {
                    GcsCombatEvent @event = new(system, 7);
                    @event.Receiver = fuse.Object;
                    fuse.Time = ContentModule.Current._gcsManager.Handle(@event);
                    GcsSettings.AddHistory(7, 0, fuse.Object);
                }
            }
            break;

            case (int)ControllerMessage.ObjectDestroyed:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                if (destroyed.Type != (uint)DestroyType.Fuse)
                {
                    break;
                }

                SystemInfo? system = SystemInfo.Get(destroyed.System);
                NpcDirectives? killer = system.FindShip(destroyed.Killer);
                NpcDirectives? victim = system.FindShip(destroyed.Object);
                if (killer == null)
                {
                    break;
                }

                if (victim != null && ContentPlayer.FindByShip(killer.GetId()) != null &&
                    ContentPlayer.FindByShip(victim.GetId()) == null)
                {
                    float attitude = 0.0f;
                    Reputations.GetGroupFeelingsTowards(killer.Reputation.GetReputation(), victim.Reputation.GetAffiliation(), ref attitude);
                    if (attitude >= ReputationScale.NeutralMinimum)
                    {
                        break;
                    }
                }

                if (GcsSettings.CanSendLine(7, system, destroyed.Killer, destroyed.Object))
                {
                    GcsCombatEvent @event = new(system, 7);
                    @event.Sender = destroyed.Killer;
                    ContentModule.Current._gcsManager.Handle(@event);
                    GcsSettings.AddHistory(7, destroyed.Killer, destroyed.Object);
                }
            }
            break;

            case ContentMessage.CombatDrift:
            {
                ShipSystemMessage drift = (ShipSystemMessage)data;
                SystemInfo? system = SystemInfo.Get(drift.System);
                if (GcsSettings.CanSendLine(13, system, drift.Ship, 0))
                {
                    GcsHandlers.HandleCombatEvent(system, 13, drift.Ship, 0);
                }
            }
            break;

            case ContentMessage.CombatState:
            {
                CombatStateMessage state = (CombatStateMessage)data;
                SystemInfo? system = SystemInfo.Get(state.System);
                switch ((int)state.Type)
                {
                    case 0:
                        if (GcsSettings.CanSendLine(9, system, state.Sender, state.Receiver))
                        {
                            GcsHandlers.HandleCombatEvent(system, 9, state.Sender, state.Receiver);
                        }
                        break;

                    case 1:
                    case 2:
                        if (GcsSettings.CanSendLine(11, system, state.Sender, state.Receiver))
                        {
                            ObjectType type = ObjectType.None;
                            SpaceObjects.GetType(state.Sender, ref type);
                            if ((type & ObjectType.Ships) != 0)
                            {
                                GcsSettings.AddHistory(11, state.Sender, state.Receiver);

                                GcsCombatEvent @event = new(system, 11);
                                @event.Detail = (int)state.Type;
                                @event.Sender = state.Sender;
                                @event.Receiver = state.Receiver;
                                ContentModule.Current._gcsManager.Handle(@event);
                            }
                        }
                        break;

                    case 3:
                    case 4:
                        if (GcsSettings.CanSendLine(10, system, state.Sender, state.Receiver))
                        {
                            GcsSettings.AddHistory(10, state.Sender, state.Receiver);

                            GcsCombatEvent @event = new(system, 10);
                            @event.Detail = (int)state.Type;
                            @event.Sender = state.Sender;
                            @event.Receiver = state.Receiver;
                            ContentModule.Current._gcsManager.Handle(@event);
                        }
                        break;
                }
            }
            break;

            case ContentMessage.Help:
            case ContentMessage.Insights:
            {
                int kind = message == ContentMessage.Help ? 12 : 8;
                ShipObjectMessage pair = (ShipObjectMessage)data;
                SystemInfo? system = SystemInfo.Get(pair.System);
                if (GcsSettings.CanSendLine(kind, system, pair.Ship, pair.Object))
                {
                    GcsHandlers.HandleCombatEvent(system, kind, pair.Ship, pair.Object);
                }
            }
            break;

            case ContentMessage.Flee:
            {
                ShipObjectMessage flee = (ShipObjectMessage)data;
                SystemInfo? system = SystemInfo.Get(flee.System);
                if (GcsSettings.CanSendLine(14, system, flee.Ship, 0))
                {
                    GcsSettings.AddHistory(14, flee.Ship, 0);

                    GcsCombatEvent @event = new(system, 14);
                    @event.Sender = flee.Ship;
                    @event.Detail = (int)flee.Object;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case ContentMessage.FriendlyFire:
            {
                AngerMessage fire = (AngerMessage)data;
                if (!fire.Hostile)
                {
                    SystemInfo? system = SystemInfo.Get(fire.System);
                    if (GcsSettings.CanSendLine(15, system, fire.PlayerShip, fire.Object))
                    {
                        GcsHandlers.HandleCombatEvent(system, 15, fire.PlayerShip, fire.Object);
                    }
                }
            }
            break;

            case ContentMessage.NewLeader:
            {
                NpcShip?[] ships = (NpcShip?[])data;
                NpcShip? leader = ships[0];
                SystemInfo? system = leader.GetSystem();
                if (leader.IsSpacePop() && GcsSpeakers.InGroup(leader) &&
                    GcsSettings.CanSendLine(16, system, leader.GetId(), ships[1].GetId()))
                {
                    GcsHandlers.HandleCombatEvent(system, 16, leader.GetId(), ships[1].GetId());
                }
            }
            break;
        }
    }
}
