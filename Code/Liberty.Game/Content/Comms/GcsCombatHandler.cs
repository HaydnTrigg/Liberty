using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsCombatHandler : GcsHandler
{
    public override void Handle(ControllerMessage message)
    {
        switch (message)
        {
            case DamageMessage damage:
            {
                DamageCause cause = damage.Cause;
                if (!(damage.Damage > 0.0f) || cause < DamageCause.Gun || (cause > DamageCause.Missile && cause != DamageCause.Mine))
                {
                    break;
                }

                SystemInfo? system = SystemInfo.Get(damage.System);
                ObjectType type = ObjectType.None;
                if (!SpaceObjects.GetType(damage.Object, ref type) ||
                    !GcsSettings.CanSendLine(GcsEventKind.Damage, system, damage.Inflictor, damage.Object))
                {
                    break;
                }

                float health = 0;
                SpaceObjects.GetRelativeHealth(damage.Object, ref health);
                if (health < 1.0f)
                {
                    GcsSettings.AddHistory(GcsEventKind.Damage, damage.Inflictor, damage.Object);

                    GcsCombatEvent @event = new(system, GcsEventKind.Damage);
                    @event.Sender = damage.Inflictor;
                    @event.Receiver = damage.Object;
                    @event.Health = health;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case DeathFuseMessage fuse:
            {
                SystemInfo system = SystemInfo.Require(fuse.System);
                if (system.FindShip(fuse.Object) != null && GcsSettings.CanSendLine(GcsEventKind.Kill, system, ObjectId.None, fuse.Object))
                {
                    GcsCombatEvent @event = new(system, GcsEventKind.Kill);
                    @event.Receiver = fuse.Object;
                    fuse.Time = ContentModule.Current._gcsManager.Handle(@event);
                    GcsSettings.AddHistory(GcsEventKind.Kill, ObjectId.None, fuse.Object);
                }
            }
            break;

            case ObjectDestroyedMessage destroyed:
            {
                if (destroyed.Type != DestroyType.Fuse)
                {
                    break;
                }

                SystemInfo system = SystemInfo.Require(destroyed.System);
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
                    Reputations.GetGroupFeelingsTowards(killer.RequiredReputation.GetReputation(), victim.RequiredReputation.GetAffiliation(), ref attitude);
                    if (attitude >= ReputationScale.NeutralMinimum)
                    {
                        break;
                    }
                }

                if (GcsSettings.CanSendLine(GcsEventKind.Kill, system, destroyed.Killer, destroyed.Object))
                {
                    GcsCombatEvent @event = new(system, GcsEventKind.Kill);
                    @event.Sender = destroyed.Killer;
                    ContentModule.Current._gcsManager.Handle(@event);
                    GcsSettings.AddHistory(GcsEventKind.Kill, destroyed.Killer, destroyed.Object);
                }
            }
            break;

            case CombatDriftMessage drift:
            {
                SystemInfo? system = SystemInfo.Get(drift.System);
                if (GcsSettings.CanSendLine(GcsEventKind.CombatDrift, system, drift.Ship, ObjectId.None))
                {
                    GcsHandlers.HandleCombatEvent(system, GcsEventKind.CombatDrift, drift.Ship, ObjectId.None);
                }
            }
            break;

            case CombatStateMessage state:
            {
                SystemInfo? system = SystemInfo.Get(state.System);
                switch (state.Type)
                {
                    case CombatState.Attacking:
                        if (GcsSettings.CanSendLine(GcsEventKind.Engage, system, state.Sender, state.Receiver))
                        {
                            GcsHandlers.HandleCombatEvent(system, GcsEventKind.Engage, state.Sender, state.Receiver);
                        }
                        break;

                    case CombatState.TooHostile:
                        if (GcsSettings.CanSendLine(GcsEventKind.NoEngagement, system, state.Sender, state.Receiver))
                        {
                            ObjectType type = ObjectType.None;
                            SpaceObjects.GetType(state.Sender, ref type);
                            if (type.IsShip)
                            {
                                GcsSettings.AddHistory(GcsEventKind.NoEngagement, state.Sender, state.Receiver);

                                GcsCombatEvent @event = new(system, GcsEventKind.NoEngagement);
                                @event.CombatState = state.Type;
                                @event.Sender = state.Sender;
                                @event.Receiver = state.Receiver;
                                ContentModule.Current._gcsManager.Handle(@event);
                            }
                        }
                        break;

                    case CombatState.NoTarget:
                        if (GcsSettings.CanSendLine(GcsEventKind.AllClear, system, state.Sender, state.Receiver))
                        {
                            GcsSettings.AddHistory(GcsEventKind.AllClear, state.Sender, state.Receiver);

                            GcsCombatEvent @event = new(system, GcsEventKind.AllClear);
                            @event.Sender = state.Sender;
                            @event.Receiver = state.Receiver;
                            ContentModule.Current._gcsManager.Handle(@event);
                        }
                        break;
                }
            }
            break;

            case ShipObjectMessage pair and (HelpMessage or InsightsMessage):
            {
                GcsEventKind kind = pair is HelpMessage ? GcsEventKind.Help : GcsEventKind.Insights;
                SystemInfo? system = SystemInfo.Get(pair.System);
                if (GcsSettings.CanSendLine(kind, system, pair.Ship, pair.Object))
                {
                    GcsHandlers.HandleCombatEvent(system, kind, pair.Ship, pair.Object);
                }
            }
            break;

            case FleeMessage flee:
            {
                SystemInfo? system = SystemInfo.Get(flee.System);
                if (GcsSettings.CanSendLine(GcsEventKind.Flight, system, flee.Ship, ObjectId.None))
                {
                    GcsSettings.AddHistory(GcsEventKind.Flight, flee.Ship, ObjectId.None);

                    GcsCombatEvent @event = new(system, GcsEventKind.Flight);
                    @event.Sender = flee.Ship;
                    @event.FleeReason = flee.Reason;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case AngerMessage fire:
            {
                if (!fire.Hostile)
                {
                    SystemInfo? system = SystemInfo.Get(fire.System);
                    if (GcsSettings.CanSendLine(GcsEventKind.FriendlyFire, system, fire.PlayerShip, fire.Object))
                    {
                        GcsHandlers.HandleCombatEvent(system, GcsEventKind.FriendlyFire, fire.PlayerShip, fire.Object);
                    }
                }
            }
            break;

            case NewLeaderMessage newLeader:
            {
                NpcShip[] ships = newLeader.Ships;
                NpcShip leader = ships[0];
                if (leader.IsSpacePop() && GcsSpeakers.InGroup(leader) &&
                    GcsSettings.CanSendLine(GcsEventKind.NewLeader, leader.GetSystem(), leader.GetId(), ships[1].GetId()))
                {
                    GcsHandlers.HandleCombatEvent(leader.GetSystem(), GcsEventKind.NewLeader, leader.GetId(), ships[1].GetId());
                }
            }
            break;
        }
    }
}
