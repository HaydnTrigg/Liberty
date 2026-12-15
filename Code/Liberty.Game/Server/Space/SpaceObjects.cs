using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public static class SpaceObjects
{
    private const int MaximumSolarNicknameLength = 63;

    private const int MaximumFoundObjects = 1024;

    public class CargoDescription
    {
        public GoodId Good;
        public uint Count;
    }

    public class EquipmentInfo
    {
        public EquipmentRequest Type;
        public bool Activate;
    }

    public class EquipmentScanInfo : SpaceObjects.EquipmentInfo
    {
        public ObjectId Target;
        public EquipmentItemVector Cargo = new();

        protected virtual void Destruct()
        {
            Cargo.Delete();
        }

        public void Delete() => Destruct();
    }

    public class LootInfo
    {
        public LootInfo()
        {
            System = SystemId.None;
            ArchetypeId = ArchetypeId.None;
            Infocard = StringId.None;
            Owner = ObjectId.None;
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            Position = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Count = 0;
            HitPointsFraction = 0.0f;
            CanAiTractor = true;
            IsMissionLoot = false;
            FlaggedClient = ClientId.None;
            Orientation = Matrix3.Identity;
        }

        public SystemId System;
        public ArchetypeId ArchetypeId;
        public StringId Infocard;
        public ObjectId Owner;
        public Vector Velocity;
        public Vector Position;
        public Matrix3 Orientation;
        public Vector AngularVelocity;
        public uint Count;
        public float HitPointsFraction;
        public bool CanAiTractor;
        public bool IsMissionLoot;
        public ClientId FlaggedClient;

        public void CopyFrom(LootInfo other)
        {
            System = other.System;
            ArchetypeId = other.ArchetypeId;
            Infocard = other.Infocard;
            Owner = other.Owner;
            Velocity = other.Velocity;
            Position = other.Position;
            Orientation = other.Orientation;
            AngularVelocity = other.AngularVelocity;
            Count = other.Count;
            HitPointsFraction = other.HitPointsFraction;
            CanAiTractor = other.CanAiTractor;
            IsMissionLoot = other.IsMissionLoot;
            FlaggedClient = other.FlaggedClient;
        }
    }

    public class TerminalInfo
    {
        public string Hardpoint = "";
        public TerminalType Type;
    }

    public enum PositionSelectionType
    {
        CircleXY,
        CircleYZ,
        CircleXZ,
        Box,
    }

    public class ShipInfo
    {
        public ShipInfo()
        {
            Controller = 0;
            System = SystemId.None;
            ArchetypeId = ArchetypeId.None;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            Loadout = 0;
            Vibe = -1;
            VoiceId = 0;
            Base = BaseId.None;
            HitPoints = -1;
            FlaggedClient = ClientId.None;
            Rank = 0;
            Orientation = Matrix3.Identity;
        }

        public uint Controller;
        public SystemId System;
        public ArchetypeId ArchetypeId;
        public Vector Position;
        public Vector AngularVelocity;
        public Vector Velocity;
        public Matrix3 Orientation;
        public uint Loadout;
        public OwnerList<SpaceObjects.CargoDescription> Cargo = new();
        public Costume Costume = new();
        public int Vibe;
        public uint VoiceId;
        public BaseId Base;
        public int HitPoints;
        public ClientId FlaggedClient;
        public uint Rank;
    }

    public class SolarInfo
    {
        public SolarInfo()
        {
            ArchetypeId = ArchetypeId.None;
            System = SystemId.None;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Loadout = 0;
            Vibe = -1;
            VoiceId = 0;
            Base = BaseId.None;
            Visit = VisitState.Seen;
            HitPoints = -1;
            FlaggedClient = ClientId.None;
            Nickname = "";
            Orientation = Matrix3.Identity;
        }

        public ArchetypeId ArchetypeId;
        public SystemId System;
        public Vector Position;
        public Matrix3 Orientation;
        public uint Loadout;
        public Costume Costume = new();
        public int Vibe;
        public uint VoiceId;
        public BaseId Base;
        public VisitState Visit;
        public int HitPoints;
        public string Nickname = "";
        public ClientId FlaggedClient;
    }

    public static void Create(ref ObjectId ship, SpaceObjects.ShipInfo shipInfo)
    {
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker == null)
        {
            GameLog.Error("There is no IdMaker instance.");
            return;
        }

        StarSystem? system = ServerSpace.FindStarSystem(shipInfo.System);
        if (system == null)
        {
            return;
        }

        Archetype.Ship? archetype = Archetype.GetShip(shipInfo.ArchetypeId);
        Loadout.Map? loadout = shipInfo.Loadout != 0 ? Loadout.Get(shipInfo.Loadout) : null;
        if (archetype == null || (shipInfo.Loadout != 0 && loadout == null))
        {
            return;
        }

        NewShipInfo create = new();
        create.FlaggedClient = shipInfo.FlaggedClient;
        create.Info.Costume = shipInfo.Costume;
        create.Info.VoiceId = shipInfo.VoiceId;
        create.Info.Vibe = shipInfo.Vibe;
        create.Info.Rank = shipInfo.Rank;
        create.Info.ArchetypeId = shipInfo.ArchetypeId;
        create.Info.Position = shipInfo.Position;
        create.Info.Orientation = new Quaternion(shipInfo.Orientation);
        create.Info.Velocity = shipInfo.Velocity;
        create.Info.AngularVelocity = shipInfo.AngularVelocity;
        create.Info.Loadout = shipInfo.Loadout;
        create.Info.Base = shipInfo.Base;
        create.Info.OwnerPlayer = ClientId.None;
        create.Info.HitPoints = shipInfo.HitPoints;
        archetype.GetUndamagedCollisionGroupList(create.Info.CollisionGroups);

        SubObjectIds.EquipmentIdMaker equipmentIds = new();
        if (loadout != null)
        {
            equipmentIds.CopyFrom(loadout.Maker);
        }
        AddCargoToLoadout(archetype, equipmentIds, shipInfo.Cargo, create.Info.Equipment);
        create.EquipmentIdMaker.CopyFrom(equipmentIds);

        if (!Controllers.IsController(shipInfo.Controller))
        {
            return;
        }

        create.Info.Id = idMaker.AllocateObjectId();
        system.CreateShip(create);
        if (!create.Info.Id.IsValid)
        {
            return;
        }
        ship = create.Info.Id;
    }

    public static bool CreateSolar(ref ObjectId solar, SpaceObjects.SolarInfo solarInfo)
    {
        StarSystem? system = ServerSpace.FindStarSystem(solarInfo.System);
        if (system == null || solarInfo.Nickname.Length == 0)
        {
            return false;
        }

        Archetype.Solar? archetype = Archetype.GetSolar(solarInfo.ArchetypeId);
        if (archetype == null)
        {
            return false;
        }

        solar = ObjectId.FromNickname(solarInfo.Nickname.Length > MaximumSolarNicknameLength ? solarInfo.Nickname[..MaximumSolarNicknameLength] : solarInfo.Nickname);

        NewSolarInfo create = new();
        create.Nickname.Id = solar.Value;
        create.Info.Id = solar;
        create.Info.ArchetypeId = solarInfo.ArchetypeId;
        create.Info.HitPoints = solarInfo.HitPoints;
        create.Info.Base = solarInfo.Base;
        create.Info.Costume = solarInfo.Costume;
        create.Info.VoiceId = solarInfo.VoiceId;
        create.Info.Vibe = solarInfo.Vibe;
        create.Info.Position = solarInfo.Position;
        create.Info.Orientation = new Quaternion(solarInfo.Orientation);
        create.Info.Loadout = solarInfo.Loadout;
        archetype.GetUndamagedCollisionGroupList(create.Info.CollisionGroups);
        create.Visit = solarInfo.Visit;
        create.FlaggedClient = solarInfo.FlaggedClient;
        create.Info.Dynamic = true;
        return system.CreateSolar(create) != null;
    }

    public static bool CreateLoot(ref ObjectId loot, SpaceObjects.LootInfo lootInfo)
    {
        StarSystem? system = ServerSpace.FindStarSystem(lootInfo.System);
        if (system == null)
        {
            return false;
        }

        LootLaunch launch = new();
        Archetype.Equipment? contents = Archetype.GetEquipment(lootInfo.ArchetypeId);
        if (contents == null || contents.GetLootAppearance() == null)
        {
            return false;
        }
        launch.Contents = contents;

        loot = IdMaker.GetInstance().AllocateObjectId();
        launch.Id = loot;
        launch.ContentsHitPoints = launch.Contents.HitPoints;
        launch.Units = lootInfo.Count;
        launch.Crate = launch.Contents.GetLootAppearance();
        launch.HitPoints = launch.Crate.HitPoints * lootInfo.HitPointsFraction;
        launch.Infocard = lootInfo.Infocard;
        launch.Velocity = lootInfo.Velocity;
        launch.Position = lootInfo.Position;
        launch.Orientation = lootInfo.Orientation;
        launch.AngularVelocity = lootInfo.AngularVelocity;
        launch.CanAiTractor = lootInfo.CanAiTractor;
        launch.Temporary = lootInfo.IsMissionLoot;
        launch.FlaggedClient = lootInfo.FlaggedClient;

        system.CreateLoot(lootInfo.Owner, LootKind.Content, [launch], 1);
        return true;
    }

    public static void Destroy(ObjectId @object, DestroyType type)
    {
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? system = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref system))
        {
            return;
        }

        if (system == null)
        {
            ServerSpace.DestroyHomelessObject(found);
            return;
        }

        found.ObjectDestroyed(type, ObjectId.None);
    }

    public static void SetInvincible(ObjectId @object, bool invincible, bool vulnerableToPlayers, float maxHitPointsLoss)
    {
        if (invincible)
        {
            SetInvulnerability(@object, true, !vulnerableToPlayers, maxHitPointsLoss);
            return;
        }
        SetInvulnerability(@object, false, false, 1.0f);
    }

    public static void SetInvulnerability(ObjectId @object, bool invincible, bool playerProof, float maxHitPointsLoss)
    {
        if (@object == ObjectId.None)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? system = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref system) || system == null)
        {
            return;
        }

        Invulnerability invulnerability = default;
        invulnerability.Id = InvincibilityReason.GameContent;
        invulnerability.PlayerProof = playerProof;
        invulnerability.Invulnerable = invincible;
        invulnerability.MaxHitPointsLoss = maxHitPointsLoss;
        found.SetInvulnerability(invulnerability);
    }

    public static bool ExistsAndAlive(ObjectId @object)
    {
        return @object.IsValid && ServerSpace.GetLiveObject(@object) != null;
    }

    public static void DrainShields(ObjectId @object)
    {
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }
        if (found.GetCommonObject() is not EquippedObject)
        {
            return;
        }

        ServerEquippedObject equippedObject = (ServerEquippedObject)found;
        DamageList damage = new();
        damage.SetCause(DamageCause.DrainShields);
        equippedObject.DestroyShields(damage);
        equippedObject.ApplyDamageList(damage);
    }

    public static bool GetLocation(ObjectId @object, ref Vector position, ref Matrix3 orientation)
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        if (!@object.IsValid)
        {
            return false;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return false;
        }
        position = found.GetPosition();
        orientation = found.GetOrientation();
        return true;
    }

    public static bool GetLocation(ObjectId @object, ref Vector position)
    {
        Matrix3 orientation = default;
        return GetLocation(@object, ref position, ref orientation);
    }

    public static bool GetMotion(ObjectId @object, ref Vector velocity, ref Vector angularVelocity)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return false;
        }
        velocity = found.GetVelocity();
        angularVelocity = found.GetAngularVelocity();
        return true;
    }

    public static bool GetReputation(ObjectId @object, ref int vibe)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        EquippedObject? equippedObject = found.GetCommonObject() as EquippedObject;
        if (equippedObject == null)
        {
            return false;
        }
        vibe = equippedObject.Vibe;
        return true;
    }

    public static bool GetSolarReputation(ObjectId solar, ref int vibe)
    {
        int reputation = (int)solar.Value;
        if (!global::Liberty.Game.Common.Reputation.Vibe.Verify(reputation))
        {
            return false;
        }
        vibe = reputation;
        return true;
    }

    public static bool GetSolarParent(ObjectId solar, ref ObjectId parent)
    {
        parent = ObjectId.None;
        if (solar == ObjectId.None)
        {
            return false;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(solar);
        if (found == null)
        {
            return false;
        }

        Solar? commonSolar = found.GetCommonObject() as Solar;
        if (commonSolar == null)
        {
            return false;
        }

        ref readonly IdString nickname = ref commonSolar.GetParentNickname();
        if (nickname.IsEmpty())
        {
            return false;
        }

        SpaceObject? parentObject = ServerSpace.GetLiveObject(new ObjectId(nickname.Id));
        if (parentObject == null)
        {
            return false;
        }
        parent = parentObject.GetId();
        return true;
    }

    public static bool GetType(ObjectId @object, ref ObjectType type)
    {
        type = ObjectType.None;
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        SimpleObject? simple = found.GetCommonObject() as SimpleObject;
        if (simple != null)
        {
            type = simple.GetObjectType();
        }
        return true;
    }

    public static void GetSystem(ObjectId @object, ref SystemId system)
    {
        system = SystemId.None;
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? starSystem = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref starSystem))
        {
            return;
        }
        system = starSystem != null ? starSystem.GetId() : SystemId.None;
    }

    public static bool GetHardpoint(ObjectId @object, string? name, ref Vector position, ref Matrix3 orientation)
    {
        SpaceObject? found = @object.IsValid ? ServerSpace.GetLiveObject(@object) : null;
        return found != null && Hierarchy.HardpointPosition(found.GetIndex(), name, ref position, ref orientation);
    }

    public static bool GetHardpoint(ObjectId @object, string? name, ref Vector position)
    {
        SpaceObject? found = @object.IsValid ? ServerSpace.GetLiveObject(@object) : null;
        return found != null && Hierarchy.HardpointPosition(found.GetIndex(), name, ref position);
    }

    public static bool GetRadius(ObjectId @object, ref float radius, ref Vector center)
    {
        radius = 0.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        if (!@object.IsValid)
        {
            return false;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return false;
        }
        found.GetPhysicalRadius(ref radius, ref center);
        return true;
    }

    public static void GetBurnRadius(ObjectId @object, ref float radius, ref Vector center)
    {
        radius = 0.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        if (!@object.IsValid)
        {
            return;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return;
        }
        center = found.GetPosition();
        found.GetAtmosphereRange(ref radius);
    }

    public static void GetTarget(ObjectId @object, ref ObjectId target)
    {
        target = ObjectId.None;
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        Ship? ship = found.GetCommonObject() as Ship;
        if (ship == null)
        {
            return;
        }

        SpaceObject? shipTarget = ship.GetTarget();
        target = shipTarget != null ? shipTarget.GetId() : ObjectId.None;
    }

    public static void GetVoiceId(ObjectId @object, ref uint voice)
    {
        if (@object == ObjectId.None)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? system = null;
        if (!ServerSpace.FindObject(@object, ref found, ref system) || system == null)
        {
            return;
        }

        ServerObject? live = LiveObject(@object);
        if (live == null)
        {
            return;
        }

        EquippedObject? equippedObject = live.GetCommonObject() as EquippedObject;
        if (equippedObject == null)
        {
            return;
        }
        voice = equippedObject.VoiceId;
    }

    public static bool SendComm(ObjectId sender, ObjectId receiver, uint voice, Costume? costume, StringId name, global::System.ReadOnlySpan<uint> lines, StringId type, float delay, bool global)
    {
        if (lines.IsEmpty)
        {
            return false;
        }

        StarSystem? system = null;
        if (receiver.IsValid)
        {
            system = ServerSpace.FindObjectSystem(receiver);
        }
        if (system == null && sender.IsValid)
        {
            system = ServerSpace.FindObjectSystem(sender);
        }
        if (system == null)
        {
            return false;
        }

        uint voiceId = voice;
        Costume? comm = costume;
        StringId costumeName = name;
        if (sender.IsValid)
        {
            ServerObject? from = LiveObject(sender);
            EquippedObject? equippedObject = from?.GetCommonObject() as EquippedObject;
            if (equippedObject != null)
            {
                if (voiceId == 0)
                {
                    voiceId = equippedObject.VoiceId;
                }
                if (costume == null)
                {
                    comm = equippedObject.CommCostume;
                }
                costumeName = StringId.None;
            }
        }

        if (comm == null)
        {
            return false;
        }

        system.SendComm(sender, receiver, voiceId, comm.Value, costumeName, lines, lines.Length, type, delay, global);
        return true;
    }

    public static void JettisonEquipment(ObjectId @object, ushort id, int count)
    {
        ServerObject? found = ServerSpace.FindGameObject(@object);
        if (found == null)
        {
            return;
        }
        found.JettisonCargo(id, (uint)count, ClientId.None);
    }

    public static void ActivateEquipment(ObjectId @object, SpaceObjects.EquipmentInfo equipmentInfo)
    {
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = ServerSpace.FindGameObject(@object);
        if (found == null)
        {
            return;
        }

        switch (equipmentInfo.Type)
        {
            case EquipmentRequest.EquipmentScan:
                {
                    SpaceObjects.EquipmentScanInfo scan = (SpaceObjects.EquipmentScanInfo)equipmentInfo;
                    if (scan.Target != ObjectId.None)
                    {
                        SpaceObject? target = ServerSpace.GetLiveObject(scan.Target);
                        if (target == null)
                        {
                            return;
                        }
                        found.ScanCargo(target, scan.Cargo);
                        return;
                    }
                }
                break;

            case EquipmentRequest.EquipmentCloak:
                {
                    EquippedObject? equippedObject = found.GetCommonObject() as EquippedObject;
                    if (equippedObject == null)
                    {
                        return;
                    }

                    Equip? equipment = equippedObject.EquipManager.FindFirst(EquipType.CloakingDevice);
                    if (equipment == null)
                    {
                        return;
                    }
                    found.ToggleItem(equipment.GetId(), equipmentInfo.Activate, ClientId.None);
                    return;
                }

            case EquipmentRequest.EquipmentLights:
                {
                    EquippedObject? equippedObject = found.GetCommonObject() as EquippedObject;
                    if (equippedObject == null)
                    {
                        return;
                    }

                    EquipTraverser traverser = new(EquipType.Light);
                    for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null; equipment = equippedObject.EquipManager.Traverse(traverser))
                    {
                        if (((LightEquip)equipment).LightArchetype().DockingLight)
                        {
                            found.ToggleItem(equipment.GetId(), equipmentInfo.Activate, ClientId.None);
                        }
                    }
                    return;
                }
        }
    }

    public static void GetCargoSpaceOccupied(ObjectId @object, ref uint volume)
    {
        volume = 0;
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        Ship? ship = found.GetCommonObject() as Ship;
        if (ship == null)
        {
            return;
        }
        volume = (uint)FloatToInt(ship.ShipArchetype().HoldSize - ship.GetCargoHoldRemaining());
    }

    public static bool GetScannerRange(ObjectId @object, ref int cargoScan)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        Ship? ship = found.GetCommonObject() as Ship;
        if (ship == null)
        {
            return false;
        }

        ScannerEquip? scanner = (ScannerEquip?)ship.EquipManager.FindFirst(EquipType.Scanner);
        if (scanner == null)
        {
            return false;
        }
        if (scanner.IsDestroyed())
        {
            return false;
        }

        cargoScan = FloatToInt(scanner.GetCargoScanRange());
        return true;
    }

    public static void GetDockingTarget(ObjectId @object, ref BaseId target)
    {
        target = BaseId.None;
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        EquippedObject? equippedObject = found.GetCommonObject() as EquippedObject;
        if (equippedObject != null)
        {
            target = equippedObject.DockTarget;
            if (!target.IsValid)
            {
                target = equippedObject.Base;
            }
        }
    }

    public static bool GetTerminalInfo(ObjectId @object, int index, SpaceObjects.TerminalInfo terminal)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        EquippedObject? equippedObject = found?.GetCommonObject() as EquippedObject;
        if (equippedObject == null)
        {
            return false;
        }

        Archetype.EquippedObject? archetype = equippedObject.EquippedArchetype();
        if ((uint)index >= (uint)archetype.DockInfo.Count)
        {
            return false;
        }

        Archetype.DockHardpointInfo dock = archetype.DockInfo[index];
        terminal.Hardpoint = dock.Hardpoint;
        terminal.Type = dock.Type;
        return true;
    }

    public static void GetArchetypeId(GoodId good, ref ArchetypeId archetypeId)
    {
        archetypeId = GoodList.GetArchetypeId(good);
    }

    public static bool GetJumpTarget(ObjectId @object, ref SystemId system, ref ObjectId objectId)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        Solar? solar = found.GetCommonObject() as Solar;
        if (solar == null || !solar.IsSystemGate())
        {
            return false;
        }
        system = solar.JumpSystem;
        objectId = solar.JumpDestinationObject;
        return true;
    }

    public static bool ActivateDockPoint(ObjectId @object, bool active, int dockPoint) =>
        Activate(@object, active, (uint)dockPoint);

    public static void ActivateLaneRing(ObjectId ring, bool active, ObjectId ship) =>
        Activate(ring, active, ship.Value);

    private static bool Activate(ObjectId @object, bool active, uint dockPointOrShip)
    {
        if (!@object.IsValid)
        {
            return false;
        }

        ServerObject? found = null;
        StarSystem? system = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref system))
        {
            return false;
        }

        ObjectType type = ObjectType.None;
        found.QueryObjectType(ref type);
        if (!active && type == ObjectType.AirlockGate)
        {
            return true;
        }
        return found.RequiredSystem.Activate(found, active, dockPointOrShip);
    }

    public static void RequestSpaceScript(ObjectId @object, in Vector position, SpaceScriptKind kind, ClientId client, string script)
    {
        if (!@object.IsValid)
        {
            return;
        }

        RequestSpaceScriptPacket packet = new();
        packet.Object = @object;
        packet.Position = position;
        packet.Kind = kind;
        packet.Script = script;
        ServerModule.Current.Client.SendRequestSpaceScript(client, packet);
    }

    public static bool GetEmptyPosition(SystemId system, in Transform transform, float radius, float range, SpaceObjects.PositionSelectionType type, ref Vector position)
    {
        if (radius < 0.0f || range < 0.0f)
        {
            return false;
        }

        float distance = radius;
        bool found;
        do
        {
            ObjectId[] ids = new ObjectId[MaximumFoundObjects];
            uint count = 0;
            StarSystem? starSystem = ServerSpace.FindStarSystem(system);
            if (starSystem != null)
            {
                count = starSystem.FindObjects(ids, MaximumFoundObjects, transform.Translation, distance, ObjectTypeSet.All);
            }
            if (count == 0)
            {
                starSystem = ServerSpace.FindStarSystem(system);
                if (starSystem != null)
                {
                    count = starSystem.FindObjects(ids, MaximumFoundObjects, transform.Translation, Everywhere, [ObjectType.Planet]);
                }
            }

            found = false;
            for (int tries = 0; tries < 10 && !found; tries++)
            {
                Vector offset;
                switch (type)
                {
                    case PositionSelectionType.CircleXY:
                        {
                            double angle = GameRandom.NextSingle() * (2.0 * MathConstants.Pi);
                            offset = new Vector((float)(global::System.Math.Cos(angle) * distance), (float)(global::System.Math.Sin(angle) * distance), 0.0f);
                        }
                        break;

                    case PositionSelectionType.CircleYZ:
                        {
                            double angle = GameRandom.NextSingle() * (2.0 * MathConstants.Pi);
                            offset = new Vector(0.0f, (float)(global::System.Math.Cos(angle) * distance), (float)(global::System.Math.Sin(angle) * distance));
                        }
                        break;

                    case PositionSelectionType.CircleXZ:
                        {
                            double angle = GameRandom.NextSingle() * (2.0 * MathConstants.Pi);
                            offset = new Vector((float)(global::System.Math.Cos(angle) * distance), 0.0f, (float)(global::System.Math.Sin(angle) * distance));
                        }
                        break;

                    case PositionSelectionType.Box:
                        {
                            double z = GameRandom.NextSingle();
                            double y = GameRandom.NextSingle();
                            double x = GameRandom.NextSingle();
                            offset = new Vector((float)(distance * x), (float)(distance * y), (float)(distance * z));
                        }
                        break;

                    default:
                        return false;
                }

                position = transform * offset;
                found = true;

                for (uint objectIndex = 0; objectIndex < count; objectIndex++)
                {
                    ObjectType objectType = ObjectType.None;
                    float objectRadius = 0.0f;
                    Vector center = default;
                    GetType(ids[objectIndex], ref objectType);
                    if (objectType == ObjectType.Planet)
                    {
                        GetBurnRadius(ids[objectIndex], ref objectRadius, ref center);
                    }
                    else
                    {
                        GetRadius(ids[objectIndex], ref objectRadius, ref center);
                    }

                    if ((position - center).Magnitude() - objectRadius - range <= 0.0f)
                    {
                        found = false;
                        break;
                    }
                }
            }

            distance += distance;
        }
        while (!found && distance > 0.0f);

        return found;
    }

    public static void IsPositionEmpty(SystemId system, in Vector position, float radius, ref bool empty)
    {
        empty = true;
        StarSystem? starSystem = ServerSpace.FindStarSystem(system);
        if (starSystem == null)
        {
            return;
        }

        ObjectId[] ids = new ObjectId[MaximumFoundObjects];
        if (starSystem.FindObjects(ids, MaximumFoundObjects, position, radius, ObjectTypeSet.All) != 0)
        {
            empty = false;
            return;
        }

        uint count = starSystem.FindObjects(ids, MaximumFoundObjects, position, Everywhere, [ObjectType.Planet]);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            float objectRadius = 0.0f;
            Vector center = default;
            GetBurnRadius(ids[objectIndex], ref objectRadius, ref center);
            if ((position - center).Magnitude() - objectRadius <= 0.0f)
            {
                empty = false;
                break;
            }
        }
    }

    public static void JumpIn(ObjectId ship, ObjectId gate)
    {
        if (!ship.IsValid)
        {
            return;
        }

        ServerObject? @object = null;
        StarSystem? system = null;
        if (!ServerSpace.FindLiveObject(ship, ref @object, ref system))
        {
            return;
        }

        ServerObject? gateObject = null;
        StarSystem? gateSystem = null;
        if (!ServerSpace.FindLiveObject(gate, ref gateObject, ref gateSystem) || gateObject?.GetCommonObject() is not Solar)
        {
            return;
        }

        PhysicsSystem.CreateParameters parameters = new();
        if (system == null)
        {
            ServerSpace.TakeHomelessObject(@object, parameters);
        }
        else if (gateSystem != system)
        {
            system.RemoveShip(@object, parameters);
        }

        Vector position = default;
        Matrix3 orientation = default;
        ((ServerSolar)gateObject).GetArrivalPoint(ref position, ref orientation);

        if (gateSystem != system)
        {
            gateObject.RequiredSystem.AddShip(@object, parameters, position, orientation);
        }
        gateObject.RequiredSystem.JumpIn(@object, gateObject, position, orientation);
    }

    public static void Relocate(ObjectId @object, SystemId system, in Vector position, in Matrix3 orientation)
    {
        if (!@object.IsValid)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? from = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref from))
        {
            return;
        }

        StarSystem? destination = system.IsValid ? ServerSpace.FindStarSystem(system) : null;

        PhysicsSystem.CreateParameters parameters = new();
        if (from == null)
        {
            ServerSpace.TakeHomelessObject(found, parameters);
        }
        else if (destination != from)
        {
            from.RemoveShip(found, parameters);
        }

        if (destination == null)
        {
            ServerSpace.AddHomelessObject(found, parameters);
        }
        else if (destination != from)
        {
            destination.AddShip(found, parameters, position, orientation);
            Ship? ship = found.GetCommonObject() as Ship;
            if (ship != null)
            {
                ship.SetControlExclusion(ControlExclusion.None);
            }
        }
        else
        {
            found.CommonSimpleObject().BeamObject(position, orientation, false);
        }
    }

    public static void Launch(ObjectId ship, ObjectId from, int dock)
    {
        if (!ship.IsValid)
        {
            return;
        }

        ServerObject? @object = null;
        StarSystem? system = null;
        if (!ServerSpace.FindLiveObject(ship, ref @object, ref system))
        {
            return;
        }

        ServerObject? @base = null;
        StarSystem? baseSystem = null;
        if (!ServerSpace.FindLiveObject(from, ref @base, ref baseSystem))
        {
            return;
        }

        if (baseSystem != system)
        {
            PhysicsSystem.CreateParameters parameters = new();
            if (system == null)
            {
                ServerSpace.TakeHomelessObject(@object, parameters);
            }
            else
            {
                system.RemoveShip(@object, parameters);
            }

            Matrix3 orientation = default;
            orientation = Matrix3.Identity;
            @base.RequiredSystem.AddShip(@object, parameters, new Vector(0.0f, 0.0f, 0.0f), orientation);
        }

        @base.RequiredSystem.Launch((ServerShip)@object, (ServerEquippedObject)@base, dock);
    }

    public static void DockRequest(ObjectId ship, ObjectId target)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }
        @object.RequestEvent(ShipRequest.Dock, target, ObjectId.None, true, null);
    }

    public static void Dock(ObjectId ship, ObjectId target, int dock, DockHostResponse response)
    {
        if (!ship.IsValid)
        {
            return;
        }

        ServerObject? @object = LiveObject(ship);
        if (@object != null)
        {
            ServerShip? shipObject = @object as ServerShip;
            if (shipObject != null && shipObject.RequestPending)
            {
                shipObject.DockResponse(ShipRequest.Dock, response, dock);
            }

            SpaceObjects.EquipmentInfo lights = new();
            lights.Type = EquipmentRequest.EquipmentLights;
            lights.Activate = response == DockHostResponse.ProceedDock || response == DockHostResponse.DockInUse;
            ActivateEquipment(ship, lights);

            if (response == DockHostResponse.DockInUse)
            {
                return;
            }

            Ship? commonShip = @object?.GetCommonObject() as Ship;
            if (commonShip != null)
            {
                foreach (var watcher in commonShip.Followers)
                {
                    SpaceObject? follower = watcher.Get();
                    BehaviorManager? behavior = follower != null ? BehaviorManager.GetOrCreate(follower) : null;
                    if (behavior != null && ServerSpace.GetLiveObject(target) is { } host)
                    {
                        DockMessage message = new();
                        message.Ship = ship;
                        host.QueryObjectType(ref message.TargetType);
                        message.Docking = dock != -1;

                        FormationEvent formation = new();
                        formation.DockHostType = message.TargetType;
                        formation.Leader = message.Ship;
                        formation.Docking = message.Docking;

                        behavior.Receive(formation);
                    }
                }
            }
        }

        if (response == DockHostResponse.DockInUse)
        {
            return;
        }

        ServerEquippedObject? dockHost = LiveObject(target) as ServerEquippedObject;
        if (dockHost == null)
        {
            return;
        }

        if (dock >= 0)
        {
            dockHost.AddDocking(dock, ship);
        }
        else
        {
            dockHost.RemoveDocking(dock, ship);
        }
    }

    public static void FormationResponse(ObjectId ship, FormationRequestResult response)
    {
        if (!ship.IsValid)
        {
            return;
        }

        ServerShip? @object = LiveObject(ship) as ServerShip;
        if (@object == null)
        {
            return;
        }
        @object.FormationResponse(response);
    }

    public static void LaneResponse(ObjectId ship, DockHostResponse response)
    {
        if (!ship.IsValid)
        {
            return;
        }

        ServerShip? @object = LiveObject(ship) as ServerShip;
        if (@object == null)
        {
            return;
        }
        @object.DockResponse(ShipRequest.Lane, response, 0);
    }

    public static void GetRelativeHealth(ObjectId @object, ref float health)
    {
        health = 0.0f;
        if (@object == ObjectId.None)
        {
            return;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return;
        }
        found.GetStatus(ref health);
    }

    public static void SetRelativeHealth(ObjectId @object, float health)
    {
        if (health < 0.0f || health > 1.0f || @object == ObjectId.None)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }
        found.SetRelativeHealth(health);
    }

    public static void GetHealth(ObjectId @object, ref float hitPoints, ref float maxHitPoints)
    {
        maxHitPoints = 0.0f;
        hitPoints = 0.0f;
        if (!@object.IsValid)
        {
            return;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(@object);
        if (found == null)
        {
            return;
        }
        found.GetStatus(ref hitPoints, ref maxHitPoints);
    }

    public static bool GetTradelaneNextAndPrevious(ObjectId ring, ref ObjectId next, ref ObjectId previous)
    {
        if (!ring.IsValid)
        {
            return false;
        }

        ServerObject? found = LiveObject(ring);
        if (found == null)
        {
            return false;
        }

        Solar? solar = found.GetCommonObject() as Solar;
        if (solar == null)
        {
            return false;
        }
        next = solar.NextRing;
        previous = solar.PreviousRing;
        return true;
    }

    public static void LightFuse(ObjectId @object, string? fuse, float delay)
    {
        if (@object == ObjectId.None)
        {
            return;
        }

        ServerObject? live = LiveObject(@object);
        if (live?.GetCommonObject() is not EquippedObject)
        {
            return;
        }
        ServerEquippedObject found = (ServerEquippedObject)live;
        found.LightFuse(ObjectId.None, new IdString(fuse), SubObjectIds.None, delay, -1.0f);
    }

    internal const float Everywhere = -1.0f;

    internal static ServerObject? LiveObject(ObjectId id)
    {
        return (ServerObject?)ServerSpace.GetLiveObject(id);
    }

    internal static int FindPhantom(Phantom.Listener? handle)
    {
        return ServerModule.Current._phantoms.FindIndex(listener => object.ReferenceEquals(listener, handle));
    }

    public static void AddCargoToLoadout(Archetype.Ship ship, SubObjectIds.EquipmentIdMaker maker, OwnerList<SpaceObjects.CargoDescription> cargo, EquipmentItemVector equipment)
    {
        List<CacheString>? legal = ship.GetLegalHardpoints(HardpointType.CargoPod);
        if (legal != null && legal.Count != 0)
        {
            List<CacheString> hardpoints = legal;
            int hardpointCount = hardpoints.Count;
            int goods = 0;

            MetaNode<SpaceObjects.CargoDescription>? node = null;
            while (cargo.Traverse(ref node))
            {
                GoodInfo? good = GoodList.FindById(node.RequiredData.Good);
                Archetype.Equipment? item = good != null ? Archetype.GetEquipment(good.ArchetypeId) : null;
                if (good == null || item == null)
                {
                    return;
                }
                ArchetypeId archetypeId = good.ArchetypeId;

                Archetype.CargoPod? pod = item.GetPodAppearance();
                if (pod == null)
                {
                    GameLog.Warning($"Equipment({item.Nickname.GetString()}) has no pod_appearance.  Transport loadout aborted.");
                    return;
                }

                uint count = node.RequiredData.Count;
                int perPod = FloatToInt((float)count / hardpointCount);
                uint remaining = count;

                foreach (CacheString hardpoint in hardpoints)
                {
                    equipment.Equip.Add(new EquipmentItem());
                    EquipmentItem mount = equipment.Equip[^1];
                    mount.SetId(maker.CreateEquipmentId());
                    mount.SetArchetypeId(pod.GetId());
                    mount.SetCount(1);
                    mount.SetStatus(1.0f);
                    mount.SetHardpoint(hardpoint);
                    mount.SetEquipped(true);

                    equipment.Equip.Add(new EquipmentItem());
                    EquipmentItem contents = equipment.Equip[^1];
                    contents.SetId(maker.CreateEquipmentId());
                    contents.SetArchetypeId(archetypeId);
                    contents.SetStatus(1.0f);
                    contents.SetHardpoint(hardpoint);
                    contents.SetEquipped(false);
                    contents.SetCount(perPod);

                    remaining -= (uint)perPod;
                }

                equipment.Equip[^1].SetCount((int)remaining + perPod);

                if (++goods > 1)
                {
                    return;
                }
            }
        }
        else
        {
            MetaNode<SpaceObjects.CargoDescription>? node = null;
            while (cargo.Traverse(ref node))
            {
                equipment.Equip.Add(new EquipmentItem());
                EquipmentItem item = equipment.Equip[^1];
                item.SetId(maker.CreateEquipmentId());
                item.SetArchetypeId(GoodList.GetArchetypeId(node.RequiredData.Good));
                item.SetCount((int)node.RequiredData.Count);
                item.SetStatus(1.0f);
                item.MakeInternal();
                item.SetEquipped(false);
            }
        }
    }
}
