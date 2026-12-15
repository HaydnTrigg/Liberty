using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterLootMachine : EncounterObjectMachine
{
    public EncounterLootMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(ObjectId objectId)
    {
        return Loot.Find(objectId);
    }

    public EncounterObject Get(ObjectId objectId) => Loot.Require(objectId);

    public EncounterObjectList Loot = new();

    protected override void Destruct()
    {
        Loot.DeleteAll();
        base.Destruct();
    }

    public void Add(EncounterLoot record)
    {
        Loot.Add(record.Clone());

        EncounterLootCreatedMessage created = new() { Object = record.Object };
        SendImmediateMessage(created, Owner);
    }

    public override bool HandleEvent(StateMachineEvent @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        EncounterDropLootMessage? drop = StateMachineEvents.GetStateMessage<EncounterDropLootMessage>(@event, GetState());
        if (drop != null)
        {
            ObjectId ship = drop.Ship;
            ContentPlayer player = ContentPlayer.RequireByShip(ship);
            EncounterLoot loot = (EncounterLoot)Get(drop.Object);

            Player.RemoveCargo(loot.CarrierClient, loot.CargoId, 1);

            SpaceObjects.LootInfo info = new();
            info.System = player.RequiredSystem.GetId();
            info.ArchetypeId = GoodList.GetArchetypeId(loot.Good);
            info.Owner = player.GetShipId();

            Vector velocity = default;
            Vector spin = default;
            SpaceObjects.GetMotion(info.Owner, ref velocity, ref spin);
            info.Position = player.RequiredShip.GetPosition() + new Vector(0.0f, 10.0f, 0.0f);
            info.Velocity = velocity + new Vector(0.0f, 10.0f, 0.0f);
            info.AngularVelocity = spin;
            info.Count = 1;
            info.HitPointsFraction = GameRandom.NextSingle(0.5f, 1.0f);
            info.CanAiTractor = false;
            info.IsMissionLoot = true;
            SpaceObjects.CreateLoot(ref loot.Object, info);

            loot.State = EncounterObjectState.Alive;
            loot.Count = (int)info.Count;
            loot.CarrierClient = ClientId.None;
            loot.CargoId = SubObjectIds.None;

            EncounterLootDroppedMessage dropped = new() { Object = loot.Object, Ship = ship };
            SendImmediateMessage(dropped, Owner);
            return true;
        }

        ObjectDestroyedMessage? destroyedMessage =
            StateMachineEvents.GetControllerMessage<ObjectDestroyedMessage>(@event);
        if (destroyedMessage != null)
        {
            EncounterLoot? loot = (EncounterLoot?)Find(destroyedMessage.Object);
            if (loot != null)
            {
                loot.State = destroyedMessage.Type == DestroyType.Fuse || destroyedMessage.Type == DestroyType.Vanish ? EncounterObjectState.Destroyed : EncounterObjectState.Carried;

                if (destroyedMessage.Type == DestroyType.Fuse)
                {
                    EncounterLootDestroyedMessage destroyed = new() { Object = loot.Object };
                    SendImmediateMessage(destroyed, Owner);
                }
                else if (destroyedMessage.Type == DestroyType.Vanish)
                {
                    EncounterLootVanishedMessage vanished = new() { Object = loot.Object };
                    SendImmediateMessage(vanished, Owner);
                }

                if (loot.Kind == EncounterPartKind.CriticalLoot && Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Alive, ClientId.All).Count == 0)
                {
                    EncounterLootAllGoneMessage gone = new() { Object = loot.Object, Ship = destroyedMessage.Killer };
                    SendImmediateMessage(gone, Owner);
                }
            }
            return true;
        }

        TractoredMessage? tractoredMessage = StateMachineEvents.GetControllerMessage<TractoredMessage>(@event);
        if (tractoredMessage != null)
        {
            EncounterLoot? loot = (EncounterLoot?)Find(tractoredMessage.Loot);
            if (loot != null)
            {
                loot.Count -= (int)tractoredMessage.Count;
                loot.Good = tractoredMessage.Good;
                loot.CargoId = tractoredMessage.CargoId;
                loot.CarrierClient = ContentPlayer.RequireByShip(tractoredMessage.Ship).GetClient();
                if (loot.Count == 0)
                {
                    EncounterLootTractoredMessage tractored = new() { Object = loot.Object, Ship = tractoredMessage.Ship };
                    SendImmediateMessage(tractored, Owner);

                    if (loot.Kind == EncounterPartKind.CriticalLoot && Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Alive, ClientId.All).Count == 0)
                    {
                        EncounterLootAllGoneMessage gone = new() { Object = loot.Object, Ship = tractoredMessage.Ship };
                        SendImmediateMessage(gone, Owner);
                    }
                }
            }
            return true;
        }

        DockedMessage? dockedMessage = StateMachineEvents.GetControllerMessage<DockedMessage>(@event);
        if (dockedMessage != null)
        {
            ContentPlayer? player = ContentPlayer.FindByShip(dockedMessage.Ship);
            if (player != null)
            {
                EncounterObjectList carried = Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Carried, player.Client);
                foreach (EncounterObject? encounterObject in carried)
                {
                    EncounterLootDockedMessage docked = new() { Object = encounterObject.Object, Ship = dockedMessage.Ship, Target = dockedMessage.Target };
                    SendImmediateMessage(docked, Owner);
                }
            }
            return true;
        }

        SystemUnloadedMessage? unloaded = StateMachineEvents.GetControllerMessage<SystemUnloadedMessage>(@event);
        if (unloaded != null)
        {
            EncounterObjectList criticalLootLeft = Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Alive, ClientId.All);
            if (criticalLootLeft.Count > 0)
            {
                ObjectId objectId = criticalLootLeft[0].Object;
                SystemId system = SystemId.None;
                SpaceObjects.GetSystem(objectId, ref system);
                if (system == unloaded.System)
                {
                    SpaceObjects.Destroy(objectId, DestroyType.Vanish);
                }
            }
            return true;
        }

        return false;
    }

    public EncounterObjectList Find(LootGoal? goal, EncounterPartKind? kind, ObjectId owner, EncounterObjectState? state, ClientId client)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? encounterObject in Loot)
        {
            EncounterLoot loot = (EncounterLoot)encounterObject;
            if ((owner == ObjectId.None || loot.Owner == owner) && (client == ClientId.All || loot.CarrierClient == client) &&
                (goal == null || loot.Goal == goal) && (kind == null || loot.Kind == kind) &&
                (state == null || loot.State == state))
            {
                result.Add(encounterObject);
            }
        }
        return result;
    }
}
