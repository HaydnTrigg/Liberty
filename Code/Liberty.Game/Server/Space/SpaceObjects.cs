using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public static class SpaceObjects
{
    public class CargoDescription
    {
        public uint Good;
        public uint Count;
    }

    public class EquipmentInfo
    {
        public int Type;
        public bool Activate;
    }

    public class EquipmentScanInfo : SpaceObjects.EquipmentInfo
    {
        public uint Target;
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
            System = 0;
            ArchetypeId = 0;
            Infocard = 0;
            Owner = 0;
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            Position = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Count = 0;
            HitPointsFraction = 0.0f;
            CanAiTractor = true;
            IsMissionLoot = false;
            FlaggedClient = 0;
            Orientation = Matrix3.Identity;
        }

        public uint System;
        public uint ArchetypeId;
        public uint Infocard;
        public uint Owner;
        public Vector Velocity;
        public Vector Position;
        public Matrix3 Orientation;
        public Vector AngularVelocity;
        public uint Count;
        public float HitPointsFraction;
        public bool CanAiTractor;
        public bool IsMissionLoot;
        public uint FlaggedClient;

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
        public int Type;
    }

    public enum PositionSelectionType
    {
        CircleXY = 0,
        CircleYZ = 1,
        CircleXZ = 2,
        Box = 3,
    }

    public class ShipInfo
    {
        public ShipInfo()
        {
            Controller = 0;
            System = 0;
            ArchetypeId = 0;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            Loadout = 0;
            Vibe = -1;
            VoiceId = 0;
            Base = 0;
            HitPoints = -1;
            FlaggedClient = 0;
            Rank = 0;
            Orientation = Matrix3.Identity;
        }

        public uint Controller;
        public uint System;
        public uint ArchetypeId;
        public Vector Position;
        public Vector AngularVelocity;
        public Vector Velocity;
        public Matrix3 Orientation;
        public uint Loadout;
        public OwnerList<SpaceObjects.CargoDescription> Cargo = new();
        public Costume Costume = new();
        public int Vibe;
        public uint VoiceId;
        public uint Base;
        public int HitPoints;
        public uint FlaggedClient;
        public uint Rank;
    }

    public class SolarInfo
    {
        public SolarInfo()
        {
            ArchetypeId = 0;
            System = 0;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Loadout = 0;
            Vibe = -1;
            VoiceId = 0;
            Base = 0;
            Visit = VisitFlags.Seen;
            HitPoints = -1;
            FlaggedClient = 0;
            Nickname = "";
            Orientation = Matrix3.Identity;
        }

        public uint ArchetypeId;
        public uint System;
        public Vector Position;
        public Matrix3 Orientation;
        public uint Loadout;
        public Costume Costume = new();
        public int Vibe;
        public uint VoiceId;
        public uint Base;
        public VisitFlags Visit;
        public int HitPoints;
        public string Nickname = "";
        public uint FlaggedClient;
    }

    public static void Create(ref uint ship, SpaceObjects.ShipInfo shipInfo)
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
        create.Info.OwnerPlayer = 0;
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
        if ((create.Info.Id & ServerSpace.IdMask) == 0)
        {
            return;
        }
        ship = create.Info.Id;
    }

    public static bool CreateSolar(ref uint solar, SpaceObjects.SolarInfo solarInfo)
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

        solar = NicknameId.Create(solarInfo.Nickname.Length > 63 ? solarInfo.Nickname[..63] : solarInfo.Nickname);

        NewSolarInfo create = new();
        create.Nickname.Id = solar;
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

    public static bool CreateLoot(ref uint loot, SpaceObjects.LootInfo lootInfo)
    {
        StarSystem? system = ServerSpace.FindStarSystem(lootInfo.System);
        if (system == null)
        {
            return false;
        }

        LootLaunch launch = new();
        launch.Contents = Archetype.GetEquipment(lootInfo.ArchetypeId);
        if (launch.Contents == null || launch.Contents.GetLootAppearance() == null)
        {
            return false;
        }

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

    public static void Destroy(uint @object, DestroyType type)
    {
        if ((@object & ServerSpace.IdMask) == 0)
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

        found.ObjectDestroyed(type, 0);
    }

    public static void SetInvincible(uint @object, bool invincible, bool vulnerableToPlayers, float maxHitPointsLoss)
    {
        if (invincible)
        {
            SetInvulnerability(@object, true, !vulnerableToPlayers, maxHitPointsLoss);
            return;
        }
        SetInvulnerability(@object, false, false, 1.0f);
    }

    public static void SetInvulnerability(uint @object, bool invincible, bool playerProof, float maxHitPointsLoss)
    {
        if (@object == 0)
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
        invulnerability.Id = 3;
        invulnerability.PlayerProof = playerProof;
        invulnerability.Invulnerable = invincible;
        invulnerability.MaxHitPointsLoss = maxHitPointsLoss;
        found.SetInvulnerability(invulnerability);
    }

    public static bool ExistsAndAlive(uint @object)
    {
        return (@object & ServerSpace.IdMask) != 0 && ServerSpace.GetLiveObject(@object) != null;
    }

    public static void DrainShields(uint @object)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }
        if (ObjectCast.To<EquippedObject>(found) == null)
        {
            return;
        }

        ServerEquippedObject equippedObject = (ServerEquippedObject)found;
        DamageList damage = new();
        damage.SetCause(DamageCause.DrainShields);
        equippedObject.DestroyShields(damage);
        equippedObject.ApplyDamageList(damage);
    }

    public static bool GetLocation(uint @object, ref Vector position, ref Matrix3 orientation)
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        if ((@object & ServerSpace.IdMask) == 0)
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

    public static bool GetLocation(uint @object, ref Vector position)
    {
        Matrix3 orientation = default;
        return GetLocation(@object, ref position, ref orientation);
    }

    public static bool GetMotion(uint @object, ref Vector velocity, ref Vector angularVelocity)
    {
        if ((@object & ServerSpace.IdMask) == 0)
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

    public static bool GetReputation(uint @object, ref int vibe)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(found);
        if (equippedObject == null)
        {
            return false;
        }
        vibe = equippedObject.Vibe;
        return true;
    }

    public static bool GetSolarReputation(uint solar, ref int vibe)
    {
        if (!global::Liberty.Game.Common.Reputation.Vibe.Verify((int)solar))
        {
            return false;
        }
        vibe = (int)solar;
        return true;
    }

    public static bool GetSolarParent(uint solar, ref uint parent)
    {
        parent = 0;
        if (solar == 0)
        {
            return false;
        }

        SpaceObject? found = ServerSpace.GetLiveObject(solar);
        if (found == null)
        {
            return false;
        }

        Solar? commonSolar = ObjectCast.To<Solar>(found.GetCommonObject());
        if (commonSolar == null)
        {
            return false;
        }

        ref readonly IdString nickname = ref commonSolar.GetParentNickname();
        if (nickname.IsEmpty())
        {
            return false;
        }

        SpaceObject? parentObject = ServerSpace.GetLiveObject(nickname.Id);
        if (parentObject == null)
        {
            return false;
        }
        parent = parentObject.GetId();
        return true;
    }

    public static bool GetType(uint @object, ref ObjectType type)
    {
        type = 0;
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        SimpleObject? simple = ObjectCast.To<SimpleObject>(found);
        if (simple != null)
        {
            type = simple.GetObjectType();
        }
        return true;
    }

    public static void GetSystem(uint @object, ref uint system)
    {
        system = 0;
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? starSystem = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref starSystem))
        {
            return;
        }
        system = starSystem != null ? starSystem.GetId() : 0;
    }

    public static bool GetHardpoint(uint @object, string? name, ref Vector position, ref Matrix3 orientation)
    {
        SpaceObject? found = (@object & ServerSpace.IdMask) != 0 ? ServerSpace.GetLiveObject(@object) : null;
        return found != null && Hierarchy.HardpointPosition(found.GetIndex(), name, ref position, ref orientation);
    }

    public static bool GetHardpoint(uint @object, string? name, ref Vector position)
    {
        SpaceObject? found = (@object & ServerSpace.IdMask) != 0 ? ServerSpace.GetLiveObject(@object) : null;
        return found != null && Hierarchy.HardpointPosition(found.GetIndex(), name, ref position);
    }

    public static bool GetRadius(uint @object, ref float radius, ref Vector center)
    {
        radius = 0.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        if ((@object & ServerSpace.IdMask) == 0)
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

    public static void GetBurnRadius(uint @object, ref float radius, ref Vector center)
    {
        radius = 0.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        if ((@object & ServerSpace.IdMask) == 0)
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

    public static void GetTarget(uint @object, ref uint target)
    {
        target = 0;
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        Ship? ship = ObjectCast.To<Ship>(found);
        if (ship == null)
        {
            return;
        }

        SpaceObject? shipTarget = ship.GetTarget();
        target = shipTarget != null ? shipTarget.GetId() : 0;
    }

    public static void GetVoiceId(uint @object, ref uint voice)
    {
        if (@object == 0)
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

        EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(live);
        if (equippedObject == null)
        {
            return;
        }
        voice = equippedObject.VoiceId;
    }

    public static bool SendComm(uint sender, uint receiver, uint voice, Costume? costume, uint name, global::System.ReadOnlySpan<uint> lines, uint type, float delay, bool global)
    {
        if (lines.IsEmpty)
        {
            return false;
        }

        StarSystem? system = null;
        if ((receiver & ServerSpace.IdMask) != 0)
        {
            system = ServerSpace.FindObjectSystem(receiver);
        }
        if (system == null && (sender & ServerSpace.IdMask) != 0)
        {
            system = ServerSpace.FindObjectSystem(sender);
        }
        if (system == null)
        {
            return false;
        }

        uint voiceId = voice;
        Costume? comm = costume;
        uint costumeName = name;
        if ((sender & ServerSpace.IdMask) != 0)
        {
            ServerObject? from = LiveObject(sender);
            EquippedObject? equippedObject = from != null ? ObjectCast.To<EquippedObject>(from) : null;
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
                costumeName = 0;
            }
        }

        if (comm == null)
        {
            return false;
        }

        system.SendComm(sender, receiver, voiceId, comm.Value, costumeName, lines, lines.Length, type, delay, global);
        return true;
    }

    public static void JettisonEquipment(uint @object, ushort id, int count)
    {
        ServerObject? found = ServerSpace.FindGameObject(@object);
        if (found == null)
        {
            return;
        }
        found.JettisonCargo(id, (uint)count, 0);
    }

    public static void ActivateEquipment(uint @object, SpaceObjects.EquipmentInfo? equipmentInfo)
    {
        if ((@object & ServerSpace.IdMask) == 0)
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
            case (int)EquipmentRequest.EquipmentScan:
                {
                    SpaceObjects.EquipmentScanInfo scan = (SpaceObjects.EquipmentScanInfo)equipmentInfo;
                    if (scan.Target != 0)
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

            case (int)EquipmentRequest.EquipmentCloak:
                {
                    EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(found);
                    if (equippedObject == null)
                    {
                        return;
                    }

                    Equip? equipment = equippedObject.EquipManager.FindFirst(EquipType.CloakingDevice);
                    if (equipment == null)
                    {
                        return;
                    }
                    found.ToggleItem(equipment.GetId(), equipmentInfo.Activate, 0);
                    return;
                }

            case (int)EquipmentRequest.EquipmentLights:
                {
                    EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(found);
                    if (equippedObject == null)
                    {
                        return;
                    }

                    EquipTraverser traverser = new(EquipType.Light);
                    for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null; equipment = equippedObject.EquipManager.Traverse(traverser))
                    {
                        if (((LightEquip)equipment).LightArchetype().DockingLight)
                        {
                            found.ToggleItem(equipment.GetId(), equipmentInfo.Activate, 0);
                        }
                    }
                    return;
                }
        }
    }

    public static void GetCargoSpaceOccupied(uint @object, ref uint volume)
    {
        volume = 0;
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        Ship? ship = ObjectCast.To<Ship>(found);
        if (ship == null)
        {
            return;
        }
        volume = (uint)FloatToInt(ship.ShipArchetype().HoldSize - ship.GetCargoHoldRemaining());
    }

    public static bool GetScannerRange(uint @object, ref int cargoScan)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        Ship? ship = ObjectCast.To<Ship>(found);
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

    public static void GetDockingTarget(uint @object, ref uint target)
    {
        target = 0;
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return;
        }

        EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(found);
        if (equippedObject != null)
        {
            target = equippedObject.DockTarget;
            if ((target & ServerSpace.IdMask) == 0)
            {
                target = equippedObject.Base;
            }
        }
    }

    public static bool GetTerminalInfo(uint @object, int index, SpaceObjects.TerminalInfo terminal)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        EquippedObject? equippedObject = found != null ? ObjectCast.To<EquippedObject>(found) : null;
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

    public static void GetArchetypeId(uint good, ref uint archetypeId)
    {
        archetypeId = GoodList.GetArchetypeId(good);
    }

    public static bool GetJumpTarget(uint @object, ref uint system, ref uint objectId)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(@object);
        if (found == null)
        {
            return false;
        }

        Solar? solar = ObjectCast.To<Solar>(found);
        if (solar == null || solar.Type != (solar.Type & ObjectType.Gates))
        {
            return false;
        }
        system = solar.JumpSystem;
        objectId = solar.JumpDestinationObject;
        return true;
    }

    public static bool Activate(uint @object, bool active, int index)
    {
        if ((@object & ServerSpace.IdMask) == 0)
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
        if (!active && (type & ObjectType.AirlockGate) != 0)
        {
            return true;
        }
        return system.Activate(found, active, (uint)index);
    }

    public static void RequestSpaceScript(uint @object, in Vector position, int kind, uint client, string? script)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        RequestSpaceScriptPacket packet = new();
        packet.Object = @object;
        packet.Position = position;
        packet.Kind = kind;
        packet.Script = script!;
        ServerModule.Current._client.SendRequestSpaceScript(client, packet);
    }

    public static bool GetEmptyPosition(uint system, in Transform transform, float radius, float range, SpaceObjects.PositionSelectionType type, ref Vector position)
    {
        if (radius < 0.0f || range < 0.0f)
        {
            return false;
        }

        float distance = radius;
        bool found;
        do
        {
            uint[] ids = new uint[1024];
            uint count = 0;
            StarSystem? starSystem = ServerSpace.FindStarSystem(system);
            if (starSystem != null)
            {
                count = starSystem.FindObjects(ids, 1024, transform.Translation, distance, ObjectType.All);
            }
            if (count == 0)
            {
                starSystem = ServerSpace.FindStarSystem(system);
                if (starSystem != null)
                {
                    count = starSystem.FindObjects(ids, 1024, transform.Translation, Everywhere, ObjectType.Planet);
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
                    if ((objectType & ObjectType.Planet) != 0)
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

    public static void IsPositionEmpty(uint system, in Vector position, float radius, ref bool empty)
    {
        empty = true;
        StarSystem? starSystem = ServerSpace.FindStarSystem(system);
        if (starSystem == null)
        {
            return;
        }

        uint[] ids = new uint[1024];
        if (starSystem.FindObjects(ids, 1024, position, radius, ObjectType.All) != 0)
        {
            empty = false;
            return;
        }

        uint count = starSystem.FindObjects(ids, 1024, position, Everywhere, ObjectType.Planet);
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

    public static void JumpIn(uint ship, uint gate)
    {
        if ((ship & ServerSpace.IdMask) == 0)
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
        if (!ServerSpace.FindLiveObject(gate, ref gateObject, ref gateSystem) || ObjectCast.To<Solar>(gateObject) == null)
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
            gateSystem.AddShip(@object, parameters, position, orientation);
        }
        gateSystem.JumpIn(@object, gateObject, position, orientation);
    }

    public static void Relocate(uint @object, uint system, in Vector position, in Matrix3 orientation)
    {
        if ((@object & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? found = null;
        StarSystem? from = null;
        if (!ServerSpace.FindLiveObject(@object, ref found, ref from))
        {
            return;
        }

        StarSystem? destination = (system & ServerSpace.IdMask) != 0 ? ServerSpace.FindStarSystem(system) : null;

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
            Ship? ship = ObjectCast.To<Ship>(found);
            if (ship != null)
            {
                ship.SetControlExclusion(ControlExclusion.None);
            }
        }
        else
        {
            found.Link.CommonObject.BeamObject(position, orientation, false);
        }
    }

    public static void Launch(uint ship, uint from, int dock)
    {
        if ((ship & ServerSpace.IdMask) == 0)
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
            baseSystem.AddShip(@object, parameters, new Vector(0.0f, 0.0f, 0.0f), orientation);
        }

        baseSystem.Launch(@object as ServerShip, @base as ServerEquippedObject, dock);
    }

    public static void DockRequest(uint ship, uint target)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }
        @object.RequestEvent(ShipRequest.Dock, target, DockRequestParameter, true, null);
    }

    public static void Dock(uint ship, uint target, int dock, DockHostResponse response)
    {
        if ((ship & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerObject? @object = LiveObject(ship);
        if (@object != null)
        {
            ServerShip? shipObject = @object as ServerShip;
            if (shipObject != null && shipObject.RequestPending)
            {
                shipObject.RequestResponse(ShipRequest.Dock, (uint)response, (uint)dock);
            }

            SpaceObjects.EquipmentInfo lights = new();
            lights.Type = (int)EquipmentRequest.EquipmentLights;
            lights.Activate = (int)response == 4 || (int)response == 3;
            ActivateEquipment(ship, lights);

            if ((int)response == 3)
            {
                return;
            }

            Ship? commonShip = ObjectCast.To<Ship>(@object);
            if (commonShip != null)
            {
                foreach (var watcher in commonShip.Followers)
                {
                    SpaceObject? follower = watcher.Get();
                    BehaviorManager? behavior = follower != null ? BehaviorManager.GetOrCreate(follower) : null;
                    SpaceObject? host = behavior != null ? ServerSpace.GetLiveObject(target) : null;
                    if (host != null)
                    {
                        DockMessage message = new();
                        message.Ship = ship;
                        host.QueryObjectType(ref message.TargetType);
                        message.Docking = dock != -1;

                        FormationEvent formation = new();
                        formation.DockHostType = message.TargetType;
                        formation.Leader = message.Ship;
                        formation.Docking = message.Docking;

                        BehaviorEvent notify = new();
                        notify.Type = BehaviorMessage.Dock;
                        notify.Data = formation;
                        behavior.Receive(notify);
                    }
                }
            }
        }

        if ((int)response == 3)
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

    public static void FormationResponse(uint ship, FormationRequestResult response)
    {
        if ((ship & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerShip? @object = LiveObject(ship) as ServerShip;
        if (@object == null)
        {
            return;
        }
        @object.RequestResponse(ShipRequest.Formation, (uint)response, 0);
    }

    public static void LaneResponse(uint ship, int response)
    {
        if ((ship & ServerSpace.IdMask) == 0)
        {
            return;
        }

        ServerShip? @object = LiveObject(ship) as ServerShip;
        if (@object == null)
        {
            return;
        }
        @object.RequestResponse(ShipRequest.Lane, (uint)response, 0);
    }

    public static void GetRelativeHealth(uint @object, ref float health)
    {
        health = 0.0f;
        if (@object == 0)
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

    public static void SetRelativeHealth(uint @object, float health)
    {
        if (health < 0.0f || health > 1.0f || @object == 0)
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

    public static void GetHealth(uint @object, ref float hitPoints, ref float maxHitPoints)
    {
        maxHitPoints = 0.0f;
        hitPoints = 0.0f;
        if ((@object & ServerSpace.IdMask) == 0)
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

    public static bool GetTradelaneNextAndPrevious(uint ring, ref uint next, ref uint previous)
    {
        if ((ring & ServerSpace.IdMask) == 0)
        {
            return false;
        }

        ServerObject? found = LiveObject(ring);
        if (found == null)
        {
            return false;
        }

        Solar? solar = ObjectCast.To<Solar>(found);
        if (solar == null)
        {
            return false;
        }
        next = solar.NextRing;
        previous = solar.PreviousRing;
        return true;
    }

    public static void LightFuse(uint @object, string? fuse, float delay)
    {
        if (@object == 0)
        {
            return;
        }

        ServerObject? live = LiveObject(@object);
        if (ObjectCast.To<EquippedObject>(live) == null)
        {
            return;
        }
        ServerEquippedObject found = (ServerEquippedObject)live;
        found.LightFuse(0, new IdString(fuse), SubObjectIds.None, delay, -1.0f);
    }

    internal const uint DockRequestParameter = 0;

    internal const float Everywhere = -1.0f;

    internal static ServerObject? LiveObject(uint id)
    {
        return (ServerObject?)ServerSpace.GetLiveObject(id);
    }

    internal static int FindPhantom(object? handle)
    {
        return ServerModule.Current._phantoms.FindIndex(listener => object.ReferenceEquals(listener, handle));
    }

    public static void AddCargoToLoadout(Archetype.Ship? ship, SubObjectIds.EquipmentIdMaker maker, OwnerList<SpaceObjects.CargoDescription> cargo, EquipmentItemVector equipment)
    {
        List<CacheString>? legal = ship!.GetLegalHardpoints((HardpointType)14);
        if (legal != null && legal.Count != 0)
        {
            List<CacheString> hardpoints = legal;
            int hardpointCount = hardpoints.Count;
            int goods = 0;

            MetaNode<SpaceObjects.CargoDescription>? node = null;
            while (cargo.Traverse(ref node))
            {
                GoodInfo? good = GoodList.FindById(node!.Data!.Good);
                Archetype.Equipment? item = good != null ? Archetype.GetEquipment(good.ArchetypeId) : null;
                if (item == null)
                {
                    return;
                }
                uint archetypeId = good!.ArchetypeId;

                Archetype.CargoPod? pod = item.GetPodAppearance();
                if (pod == null)
                {
                    GameLog.Warning($"Equipment({item.Nickname.GetString()}) has no pod_appearance.  Transport loadout aborted.");
                    return;
                }

                uint count = node.Data.Count;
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
                item.SetArchetypeId(GoodList.GetArchetypeId(node!.Data!.Good));
                item.SetCount((int)node.Data.Count);
                item.SetStatus(1.0f);
                item.MakeInternal();
                item.SetEquipped(false);
            }
        }
    }
}
