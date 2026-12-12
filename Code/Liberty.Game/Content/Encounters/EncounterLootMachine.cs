using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterLootMachine : EncounterObjectMachine
{
    public EncounterLootMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? Find(uint objectId)
    {
        return Loot.Find(objectId);
    }

    public EncounterObjectList Loot = new();

    protected override void Destruct()
    {
        Loot.DeleteAll();
        base.Destruct();
    }

    public void Add(EncounterLoot record)
    {
        Loot.Add(record.Clone());

        LootStateMessage created = new(EncounterMessageId.LootCreated, record.Object, 0);
        SendImmediateMessage(created, Owner);
    }

    public override bool HandleEvent(StateMachineEvent? @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.DropLoot);
        if (message != null)
        {
            LootStateMessage drop = (LootStateMessage)message;
            uint ship = drop.Value;
            ContentPlayer? player = ContentPlayer.FindByShip(ship);
            EncounterLoot? loot = (EncounterLoot?)Find(drop.Object);

            Player.RemoveCargo(loot!.CarrierClient, loot.CargoId, 1);

            SpaceObjects.LootInfo info = new();
            info.System = player!.GetSystem()!.GetId();
            info.ArchetypeId = GoodList.GetArchetypeId(loot.Good);
            info.Owner = player.GetShipId();

            Vector velocity = default;
            Vector spin = default;
            SpaceObjects.GetMotion(info.Owner, ref velocity, ref spin);
            info.Position = player.GetShip()!.GetPosition() + new Vector(0.0f, 10.0f, 0.0f);
            info.Velocity = velocity + new Vector(0.0f, 10.0f, 0.0f);
            info.AngularVelocity = spin;
            info.Count = 1;
            info.HitPointsFraction = GameRandom.NextSingle(0.5f, 1.0f);
            info.CanAiTractor = false;
            info.IsMissionLoot = true;
            SpaceObjects.CreateLoot(ref loot.Object, info);

            loot.State = EncounterObjectState.Alive;
            loot.Count = (int)info.Count;
            loot.CarrierClient = 0;
            loot.CargoId = SubObjectIds.None;

            LootStateMessage dropped = new(EncounterMessageId.LootDropped, loot.Object, ship);
            SendImmediateMessage(dropped, Owner);
            return true;
        }

        ObjectDestroyedMessage? destroyedMessage =
            (ObjectDestroyedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.ObjectDestroyed);
        if (destroyedMessage != null)
        {
            EncounterLoot? loot = (EncounterLoot?)Find(destroyedMessage.Object);
            if (loot != null)
            {
                loot.State = destroyedMessage.Type == (uint)DestroyType.Fuse || destroyedMessage.Type == (uint)DestroyType.Vanish ? EncounterObjectState.Destroyed : EncounterObjectState.Carried;

                if (destroyedMessage.Type == (uint)DestroyType.Fuse)
                {
                    LootStateMessage destroyed = new(EncounterMessageId.LootDestroyed, loot.Object, 0);
                    SendImmediateMessage(destroyed, Owner);
                }
                else if (destroyedMessage.Type == (uint)DestroyType.Vanish)
                {
                    LootStateMessage vanished = new(EncounterMessageId.LootVanished, loot.Object, 0);
                    SendImmediateMessage(vanished, Owner);
                }

                if (loot.Kind == EncounterPartKind.CriticalLoot && Find(0, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Alive, 0).Count == 0)
                {
                    LootStateMessage gone = new(EncounterMessageId.LootAllGone, loot.Object, destroyedMessage.Killer);
                    SendImmediateMessage(gone, Owner);
                }
            }
            return true;
        }

        TractoredMessage? tractoredMessage = (TractoredMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Tractored);
        if (tractoredMessage != null)
        {
            EncounterLoot? loot = (EncounterLoot?)Find(tractoredMessage.Loot);
            if (loot != null)
            {
                loot.Count -= (int)tractoredMessage.Count;
                loot.Good = tractoredMessage.Good;
                loot.CargoId = tractoredMessage.CargoId;
                loot.CarrierClient = ContentPlayer.FindByShip(tractoredMessage.Ship)!.GetClient();
                if (loot.Count == 0)
                {
                    LootStateMessage tractored = new(EncounterMessageId.LootTractored, loot.Object, tractoredMessage.Ship);
                    SendImmediateMessage(tractored, Owner);

                    if (loot.Kind == EncounterPartKind.CriticalLoot && Find(0, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Alive, 0).Count == 0)
                    {
                        LootStateMessage gone = new(EncounterMessageId.LootAllGone, loot.Object, tractoredMessage.Ship);
                        SendImmediateMessage(gone, Owner);
                    }
                }
            }
            return true;
        }

        DockedMessage? dockedMessage = (DockedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Docked);
        if (dockedMessage != null)
        {
            ContentPlayer? player = ContentPlayer.FindByShip(dockedMessage.Ship);
            if (player != null)
            {
                EncounterObjectList carried = Find(0, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Carried, player.Client);
                foreach (EncounterObject? encounterObject in carried)
                {
                    LootPlayerMessage docked = new(EncounterMessageId.LootDocked, encounterObject!.Object, dockedMessage.Ship, dockedMessage.Target);
                    SendImmediateMessage(docked, Owner);
                }
            }
            return true;
        }

        object? systemData = StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.SystemUnloaded);
        if (systemData != null)
        {
            uint unloadedSystem = (uint)systemData;
            EncounterObjectList criticalLootLeft = Find(0, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Alive, 0);
            if (criticalLootLeft.Count > 0)
            {
                uint objectId = criticalLootLeft[0]!.Object;
                uint system = 0;
                SpaceObjects.GetSystem(objectId, ref system);
                if (system == unloadedSystem)
                {
                    SpaceObjects.Destroy(objectId, DestroyType.Vanish);
                }
            }
            return true;
        }

        return false;
    }

    public EncounterObjectList Find(int goal, int kind, uint owner, int state, uint client)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? encounterObject in Loot)
        {
            EncounterLoot loot = (EncounterLoot)encounterObject!;
            if ((owner == 0 || loot.Owner == owner) && (client == 0 || loot.CarrierClient == client) &&
                (goal == 0 || loot.Goal == goal) && (kind == 0 || loot.Kind == kind) &&
                (state == 0 || loot.State == state))
            {
                result.Add(encounterObject);
            }
        }
        return result;
    }
}
