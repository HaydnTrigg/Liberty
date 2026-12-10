
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubSpace_cpp;

public static partial class Pub
{
    public static partial class SpaceObj
    {
        public static int Create(ref uint ship, Pub.SpaceObj.ShipInfo info)
        {
            CFLIDMaker? ids = CFLIDMaker.GetInstance();
            if (ids == null)
            {
                SERVER_ERROR("Server/Space/pubSpace.cpp", 94, "%s", "Failed to grab instance of global ID maker.\n");
                return -1;
            }

            StarSystem? system = FindStarSystem(info.system);
            if (system == null)
            {
                return -1;
            }

            Archetype.Ship? archetype = Archetype.GetShip(info.archID);
            Loadout.Map? loadout = info.loadout != 0 ? Loadout.Get(info.loadout) : null;
            if (archetype == null || (info.loadout != 0 && loadout == null))
            {
                return -4;
            }

            NewShipInfo create = new();
            create.flag = info.flag;
            create.info.costume = info.costume;
            create.info.voiceID = info.voiceID;
            create.info.vibe = info.vibe;
            create.info.rank = info.rank;
            create.info.groupName = info.groupName;
            create.info.archID = info.archID;
            create.info.pos = info.position;
            create.info.orientation = new Quaternion(info.orientation);
            create.info.velocity = info.velocity;
            create.info.angularVelocity = info.angularVelocity;
            create.info.unknown6C = info.loadout;
            create.info.@base = info.@base;
            create.info.throttle = 0.0f;
            create.info.ownerPlayer = 0;
            create.info.hitPts = info.hitPts;
            archetype.get_undamaged_collision_group_list(create.info.collisionGroups);

            SubObjectID.EquipIdMaker equipIds = new();
            if (loadout != null)
            {
                equipIds.CopyFrom(loadout.maker);
            }
            AddCargoToLoadout(archetype, equipIds, info.cargo, create.info.equipment);
            create.equipIdMaker.CopyFrom(equipIds);

            if (!IsController(info.controller))
            {
                return -4;
            }

            create.info.id = ids.AllocateObjectID();
            system.create_ship(create);
            if ((create.info.id & ID_MASK) == 0)
            {
                return -1;
            }
            ship = create.info.id;
            return 0;
        }

        public static int CreateSolar(ref uint solar, Pub.SpaceObj.SolarInfo info)
        {
            StarSystem? system = FindStarSystem(info.system);
            if (system == null || info.nickname.Length == 0)
            {
                return -4;
            }

            Archetype.Solar? archetype = Archetype.GetSolar(info.archID);
            if (archetype == null)
            {
                return -4;
            }

            solar = CreateID(info.nickname);

            NewSolarInfo create = new();
            create.nickname.id = solar;
            create.info.id = solar;
            create.info.archID = info.archID;
            create.info.hitPts = info.hitPts;
            create.info.@base = info.@base;
            create.info.costume = info.costume;
            create.info.voiceID = info.voiceID;
            create.info.vibe = info.vibe;
            create.info.pos = info.position;
            create.info.orientation = new Quaternion(info.orientation);
            create.info.unknown6C = info.loadout;
            archetype.get_undamaged_collision_group_list(create.info.collisionGroups);
            create.unknownB4 = info.unknown80;
            create.flag = info.flag;
            create.info.dynamic = true;
            create.info.destructible = true;
            return system.create_solar(create) != null ? 0 : -1;
        }

        public static int CreateLoot(ref uint loot, Pub.SpaceObj.LootInfo info)
        {
            StarSystem? system = FindStarSystem(info.system);
            if (system == null)
            {
                return -4;
            }

            LootLaunch launch = new();
            launch.contents = Archetype.GetEquipment(info.archID);
            if (launch.contents == null || launch.contents.get_loot_appearance() == null)
            {
                return -4;
            }

            loot = CFLIDMaker.GetInstance().AllocateObjectID();
            launch.id = loot;
            launch.contentsHitPts = launch.contents.hitPoints;
            launch.units = info.count;
            launch.crate = launch.contents.get_loot_appearance();
            launch.hitPts = launch.crate.hitPoints * info.hitPtsPercentage;
            launch.infocard = info.infocard;
            launch.velocity = info.velocity;
            launch.position = info.position;
            launch.orientation = info.orientation;
            launch.angularVelocity = info.angularVelocity;
            launch.canAITractor = info.canAITractor;
            launch.temporary = info.isMissionLoot;
            launch.flag = info.flag;
            system.create_loot(info.owner, LOOT_CONTENT, [launch], 1);
            return 0;
        }

        public static int Destroy(uint @object, DestroyType type)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system))
            {
                return -2;
            }

            if (system == null)
            {
                DestroyHomelessObject(found);
                return -2;
            }

            found.object_destroyed(type, 0);
            return 0;
        }

        public static int SetInvincible(uint @object, bool invincible, bool from_players, float min_health)
        {
            if (invincible)
            {
                return SetInvincible2(@object, true, !from_players, min_health);
            }
            return SetInvincible2(@object, false, false, 1.0f);
        }

        public static int SetInvincible2(uint @object, bool invincible, bool from_players, float min_health)
        {
            if (@object == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system) || system == null)
            {
                return -2;
            }

            Invulnerability invulnerability = default;
            invulnerability.id = 3;
            invulnerability.playerProof = from_players;
            invulnerability.invulnerable = invincible;
            invulnerability.maxHitPtsLoss = min_health;
            found.set_invulnerability(invulnerability);
            return 0;
        }

        public static int ExistsAndAlive(uint @object)
        {
            return (@object & ID_MASK) != 0 && GetObjRW(@object) != null ? 0 : -2;
        }

        public static int GetInvincible(uint @object, ref bool player_proof, ref bool invincible, ref float max_loss)
        {
            if (@object == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system) || system == null)
            {
                return -2;
            }

            player_proof = found.is_player_proof();
            invincible = found.is_invulnerable();
            max_loss = found.get_max_hit_pts_loss();
            return 0;
        }

        public static int DrainShields(uint @object)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }
            if (CObjectCast<CEqObj>(found) == null)
            {
                return -1;
            }

            EqObj eqobj = (EqObj)found;
            DamageList damage = new();
            damage.set_cause(DC_DRAIN_SHIELDS);
            eqobj.destroy_shields(damage);
            eqobj.apply_damage_list(damage);
            return 0;
        }

        public static int GetLocation(uint @object, ref Vector position, ref Matrix3 orientation)
        {
            position = new Vector(0.0f, 0.0f, 0.0f);
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            position = found.get_position();
            orientation = found.get_orientation();
            return 0;
        }

        public static int GetMotion(uint @object, ref Vector velocity, ref Vector angular_velocity)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            velocity = found.get_velocity();
            angular_velocity = found.get_angular_velocity();
            return 0;
        }

        public static int GetRep(uint @object, ref int vibe)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(found);
            if (eqobj == null)
            {
                return -1;
            }
            vibe = eqobj.vibe;
            return 0;
        }

        public static int GetSolarRep(uint solar, ref int vibe)
        {
            if (!global::Liberty.Game.Common.Reputation.Vibe.Verify((int)solar))
            {
                return -2;
            }
            vibe = (int)solar;
            return 0;
        }

        public static int GetSolarArchetypeID(uint solar, ref uint arch_id)
        {
            arch_id = 0;
            if ((solar & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(solar);
            if (found == null)
            {
                return -2;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(found);
            if (eqobj == null)
            {
                return -1;
            }
            arch_id = eqobj.archetype.get_id();
            return 0;
        }

        public static int GetSolarArchetypeNickname(ref string nickname, int size, uint arch_id)
        {
            Archetype.Solar? archetype = Archetype.GetSolar(arch_id);
            if (archetype == null)
            {
                return -2;
            }

            string? name = archetype.archID.get_string();
            if ((uint)size <= (uint)name.Length + 1)
            {
                return -1;
            }
            nickname = Text.Fit(name, size - 1);
            return 0;
        }

        public static int GetSolarParent(uint solar, ref uint parent)
        {
            parent = 0;
            if (solar == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(solar);
            if (found == null)
            {
                return -2;
            }

            CSolar? csolar = CObjectCast<CSolar>(found.cobject());
            if (csolar == null)
            {
                return -1;
            }

            ref readonly ID_String nickname = ref csolar.GetParentNickname();
            if (nickname.IsEmpty())
            {
                return -3;
            }

            IObjRW? parentObject = GetObjRW(nickname.id);
            if (parentObject == null)
            {
                return -3;
            }
            parent = parentObject.get_id();
            return 0;
        }

        public static int GetType(uint @object, ref uint type)
        {
            type = 0;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CSimple? simple = CObjectCast<CSimple>(found);
            if (simple != null)
            {
                type = simple.get_type();
            }
            return 0;
        }

        public static int GetSystem(uint @object, ref uint system)
        {
            system = 0;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? starSystem = null;
            if (!FindLiveObject(@object, ref found, ref starSystem))
            {
                return -2;
            }
            system = starSystem != null ? starSystem.get_id() : 0;
            return 0;
        }

        public static int GetHardpoint(uint @object, string? name, ref Vector position, ref Matrix3 orientation)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            return HardpointPosition(found.get_index(), name, ref position, ref orientation) ? 0 : -3;
        }

        public static int GetRadius(uint @object, ref float radius, ref Vector center)
        {
            radius = 0.0f;
            center = new Vector(0.0f, 0.0f, 0.0f);
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            found.get_physical_radius(ref radius, ref center);
            return 0;
        }

        public static int GetBurnRadius(uint @object, ref float radius, ref Vector center)
        {
            radius = 0.0f;
            center = new Vector(0.0f, 0.0f, 0.0f);
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            center = found.get_position();
            found.get_atmosphere_range(ref radius);
            return 0;
        }

        public static int GetMass(uint @object, ref float mass)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            mass = found.get_mass();
            return 0;
        }

        public static int GetCenterOfMass(uint @object, ref Vector center)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }
            center = found.csimple().get_center_of_mass();
            return 0;
        }

        public static int AddImpulse(uint @object, in Vector impulse, in Vector point)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CSimple? simple = found.csimple();
            if (simple.physical != null)
            {
                PhySys.AddImpulseAtPoint(simple, impulse, point);
            }
            return 0;
        }

        public static int GetTarget(uint @object, ref uint target)
        {
            target = 0;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CShip? ship = CObjectCast<CShip>(found);
            if (ship == null)
            {
                return -1;
            }

            IObjRW? shipTarget = ship.get_target();
            target = shipTarget != null ? shipTarget.get_id() : 0;
            return 0;
        }

        public static int GetVoiceID(uint @object, ref uint voice)
        {
            if (@object == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindObject(@object, ref found, ref system) || system == null)
            {
                return -2;
            }

            GameObject? live = LiveObject(@object);
            if (live == null)
            {
                return -3;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(live);
            if (eqobj == null)
            {
                return -4;
            }
            voice = eqobj.voiceID;
            return 0;
        }

        public static int SendComm(uint sender, uint receiver, uint voice, in Costume costume, uint name, ref uint lines, int line_count, uint type, float delay, bool global)
        {
            if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref lines) || line_count <= 0)
            {
                return -4;
            }

            StarSystem? system = null;
            if ((receiver & ID_MASK) != 0)
            {
                system = FindObjectSystem(receiver);
            }
            if (system == null && (sender & ID_MASK) != 0)
            {
                system = FindObjectSystem(sender);
            }
            if (system == null)
            {
                return -4;
            }

            uint voiceID = voice;
            ref readonly Costume comm = ref costume;
            uint costumeName = name;
            if ((sender & ID_MASK) != 0)
            {
                GameObject? from = LiveObject(sender);
                CEqObj? eqobj = from != null ? CObjectCast<CEqObj>(from) : null;
                if (eqobj != null)
                {
                    if (voiceID == 0)
                    {
                        voiceID = eqobj.voiceID;
                    }
                    if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in costume))
                    {
                        comm = ref eqobj.commCostume;
                    }
                    costumeName = 0;
                }
            }

            if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in comm))
            {
                return -2;
            }

            system.send_comm(sender, receiver, voiceID, comm, costumeName,
                global::System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpan(ref lines, line_count), line_count, type, delay, global);
            return 0;
        }

        public static int JettisonEquipment(uint @object, ushort id, int count)
        {
            GameObject? found = FindGameObject(@object);
            if (found == null)
            {
                return -2;
            }
            return found.jettison_cargo(id, (uint)count, 0) != -2 ? 0 : -3;
        }

        public static EQUIPMENT_RTYPE ActivateEquipment(uint @object, Pub.SpaceObj.EQInfo? info)
        {
            if ((@object & ID_MASK) == 0)
            {
                return (EQUIPMENT_RTYPE)(-5);
            }

            GameObject? found = FindGameObject(@object);
            if (found == null)
            {
                return (EQUIPMENT_RTYPE)(-1);
            }

            switch (info.type)
            {
                case (int)EquipmentRequest.EQ_CRUISE:
                    if (info.unknown08 == 1)
                    {
                        return (EQUIPMENT_RTYPE)(found.toggle_cruise(true, true, 0) != 0 ? -5 : 0);
                    }
                    break;

                case (int)EquipmentRequest.EQ_SCAN:
                    {
                        Pub.SpaceObj.EQScanInfo scan = (Pub.SpaceObj.EQScanInfo)info;
                        if (scan.target != 0)
                        {
                            IObjRW? target = GetObjRW(scan.target);
                            if (target == null)
                            {
                                return (EQUIPMENT_RTYPE)(-5);
                            }
                            return (EQUIPMENT_RTYPE)(found.scan_cargo(target, scan.cargo) != 0 ? -5 : 0);
                        }
                    }
                    break;

                case (int)EquipmentRequest.EQ_CLOAK:
                    {
                        CEqObj? eqobj = CObjectCast<CEqObj>(found);
                        if (eqobj == null)
                        {
                            return (EQUIPMENT_RTYPE)(-1);
                        }

                        CEquip? equip = eqobj.equipManager.FindFirst(EQUIP_CLOAK);
                        if (equip == null)
                        {
                            return (EQUIPMENT_RTYPE)(-2);
                        }
                        found.toggle_item(equip.GetID(), info.activate, 0);
                        return (EQUIPMENT_RTYPE)0;
                    }

                case (int)EquipmentRequest.EQ_LIGHTS:
                    {
                        CEqObj? eqobj = CObjectCast<CEqObj>(found);
                        if (eqobj == null)
                        {
                            return (EQUIPMENT_RTYPE)(-1);
                        }

                        CEquipTraverser traverser = new((int)EQUIP_LIGHT);
                        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
                        {
                            if (((CELightEquip)equip).LightArch().dockingLight)
                            {
                                found.toggle_item(equip.GetID(), info.activate, 0);
                            }
                        }
                        return (EQUIPMENT_RTYPE)0;
                    }
            }
            return (EQUIPMENT_RTYPE)(-1);
        }

        public static int EnumerateCargo(uint @object, Pub.CargoEnumerator enumerator)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(found);
            if (eqobj == null)
            {
                return -2;
            }

            CEquipTraverser traverser = new((int)EQUIP_CARGO);
            for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
            {
                uint good = Arch2Good(equip.EquipArch().get_id());
                if (good != 0)
                {
                    enumerator.cargo(good, (int)((CECargo)equip).GetCount(), equip.GetID());
                }
            }
            return 0;
        }

        public static int GetCargoSpaceOccupied(uint @object, ref uint volume)
        {
            volume = 0;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CShip? ship = CObjectCast<CShip>(found);
            if (ship == null)
            {
                return -1;
            }
            volume = (uint)FloatToInt(ship.shiparch().holdSize - ship.get_cargo_hold_remaining());
            return 0;
        }

        public static int GetScannerRange(uint @object, ref int radar, ref int cargo_scan)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CShip? ship = CObjectCast<CShip>(found);
            if (ship == null)
            {
                return -1;
            }

            CEScanner? scanner = (CEScanner?)ship.equipManager.FindFirst(EQUIP_SCANNER);
            if (scanner == null)
            {
                return -2;
            }
            if (scanner.IsDestroyed())
            {
                return -3;
            }

            radar = FloatToInt(scanner.GetRadarRange());
            cargo_scan = FloatToInt(scanner.GetCargoScanRange());
            return 0;
        }

        public static int GetAtmosphereRange(uint @object, ref float range)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CSolar? solar = CObjectCast<CSolar>(found);
            if (solar == null)
            {
                range = 0.0f;
                return 0;
            }

            range = solar.atmosphereRange;
            if (range > 0.0f)
            {
                range -= solar.get_radius();
            }
            return 0;
        }

        public static int GetDockingTarget(uint @object, ref uint target)
        {
            target = 0;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(found);
            if (eqobj != null)
            {
                target = eqobj.dockTarget;
                if ((target & ID_MASK) == 0)
                {
                    target = eqobj.@base;
                }
            }
            return 0;
        }

        public static int GetTerminalInfo(uint @object, int index, Pub.SpaceObj.TerminalInfo info)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -2;
            }

            GameObject? found = LiveObject(@object);
            CEqObj? eqobj = found != null ? CObjectCast<CEqObj>(found) : null;
            if (eqobj == null)
            {
                return -2;
            }

            Archetype.EqObj? archetype = eqobj.eqobjarch();
            if ((uint)index >= (uint)archetype.dockInfo.size())
            {
                return -3;
            }

            Archetype.DockHardpointInfo dock = archetype.dockInfo[index];
            string hardpoint = info.hardpoint;
            CopyTruncated(ref hardpoint, 32, dock.hardpoint);
            info.hardpoint = hardpoint;
            info.type = dock.type;
            return 0;
        }

        public static int GetGoodID(uint @object, ref uint good)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -2;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CLoot? loot = CObjectCast<CLoot>(found);
            if (loot == null)
            {
                return -1;
            }
            good = Arch2Good(loot.contentsArch.get_id());
            return 0;
        }

        public static int GetArchetypeID(uint good, ref uint arch_id)
        {
            arch_id = Good2Arch(good);
            return arch_id != 0 ? 0 : -2;
        }

        public static int GetJumpTarget(uint @object, ref uint system, ref uint object_id)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            CSolar? solar = CObjectCast<CSolar>(found);
            if (solar == null || solar.type != (solar.type & OBJ_GATES))
            {
                return -1;
            }
            system = solar.jumpSystem;
            object_id = solar.jumpObject;
            return 0;
        }

        public static int Activate(uint @object, bool active, int index)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system))
            {
                return -2;
            }

            uint type = 0;
            found.get_type(ref type);
            if (!active && (type & OBJ_AIRLOCK_GATE) != 0)
            {
                return 0;
            }
            return system.activate(found, active, (uint)index) ? 0 : -3;
        }

        public static int RequestSpaceScript(uint @object, in Vector position, int kind, uint client, string? script)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            FLPACKET_REQUESTSPACESCRIPT info = new();
            info.unknown000 = @object;
            info.unknown108 = position;
            info.unknown114 = kind;
            string text = info.script;
            CopyTruncated(ref text, 260, script);
            info.script = text;
            pClient.Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(client, info);
            return 0;
        }

        public static int GetEmptyPos(uint system, in Transform transform, float radius, float range, Pub.SpaceObj.PosSelectionType type, ref Vector position)
        {
            if (radius < 0.0f || range < 0.0f)
            {
                return -4;
            }

            int result = -4;
            float distance = radius;
            bool found;
            do
            {
                uint[] ids = new uint[1024];
                uint count = 0;
                StarSystem? starSystem = FindStarSystem(system);
                if (starSystem != null)
                {
                    count = starSystem.find_objects(ids, 1024, transform.Translation, distance, OBJ_ALL);
                }
                if (count == 0)
                {
                    starSystem = FindStarSystem(system);
                    if (starSystem != null)
                    {
                        count = starSystem.find_objects(ids, 1024, transform.Translation, EVERYWHERE, OBJ_PLANET);
                    }
                }

                found = false;
                for (int tries = 0; tries < 10 && !found; tries++)
                {
                    Vector offset;
                    switch ((int)type)
                    {
                        case 0:
                            {
                                double angle = CRuntime.rand() * (1.0f / 32768.0f) * (2.0 * MathConstants.Pi);
                                offset = new Vector((float)(global::System.Math.Cos(angle) * distance), (float)(global::System.Math.Sin(angle) * distance), 0.0f);
                            }
                            break;

                        case 1:
                            {
                                double angle = CRuntime.rand() * (1.0f / 32768.0f) * (2.0 * MathConstants.Pi);
                                offset = new Vector(0.0f, (float)(global::System.Math.Cos(angle) * distance), (float)(global::System.Math.Sin(angle) * distance));
                            }
                            break;

                        case 2:
                            {
                                double angle = CRuntime.rand() * (1.0f / 32768.0f) * (2.0 * MathConstants.Pi);
                                offset = new Vector((float)(global::System.Math.Cos(angle) * distance), 0.0f, (float)(global::System.Math.Sin(angle) * distance));
                            }
                            break;

                        case 3:
                            {
                                double z = CRuntime.rand() * (1.0f / 32768.0f);
                                double y = CRuntime.rand() * (1.0f / 32768.0f);
                                double x = CRuntime.rand() * (1.0f / 32768.0f);
                                offset = new Vector((float)(distance * x), (float)(distance * y), (float)(distance * z));
                            }
                            break;

                        default:
                            return result;
                    }

                    position = transform * offset;
                    found = true;
                    result = 0;

                    for (uint i = 0; i < count; i++)
                    {
                        uint objectType = 0;
                        float objectRadius = 0.0f;
                        Vector center = default;
                        GetType(ids[i], ref objectType);
                        if ((objectType & OBJ_PLANET) != 0)
                        {
                            GetBurnRadius(ids[i], ref objectRadius, ref center);
                        }
                        else
                        {
                            GetRadius(ids[i], ref objectRadius, ref center);
                        }

                        if ((position - center).Magnitude() - objectRadius - range <= 0.0f)
                        {
                            found = false;
                            result = -1;
                            break;
                        }
                    }
                }

                distance += distance;
            }
            while (!found && distance > 0.0f);

            return result;
        }

        public static int IsPosEmpty(uint system, in Vector position, float radius, ref bool empty)
        {
            empty = true;
            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return -1;
            }

            uint[] ids = new uint[1024];
            if (starSystem.find_objects(ids, 1024, position, radius, OBJ_ALL) != 0)
            {
                empty = false;
                return 0;
            }

            uint count = starSystem.find_objects(ids, 1024, position, EVERYWHERE, OBJ_PLANET);
            for (uint i = 0; i < count; i++)
            {
                float objectRadius = 0.0f;
                Vector center = default;
                GetBurnRadius(ids[i], ref objectRadius, ref center);
                if ((position - center).Magnitude() - objectRadius <= 0.0f)
                {
                    empty = false;
                    break;
                }
            }
            return 0;
        }

        public static int JumpIn(uint ship, uint gate)
        {
            if ((ship & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? @object = null;
            StarSystem? system = null;
            if (!FindLiveObject(ship, ref @object, ref system))
            {
                return -2;
            }

            GameObject? gateObject = null;
            StarSystem? gateSystem = null;
            if (!FindLiveObject(gate, ref gateObject, ref gateSystem) || CObjectCast<CSolar>(gateObject) == null)
            {
                return -3;
            }

            PhySys.CreateParms parms = new();
            if (system == null)
            {
                TakeHomelessObject(@object, parms);
            }
            else if (gateSystem != system)
            {
                system.remove_ship(@object, parms);
            }

            Vector position = default;
            Matrix3 orientation = default;
            ((Solar)gateObject).get_arrival_point(@object, ref position, ref orientation);

            if (gateSystem != system)
            {
                gateSystem.add_ship(@object, parms, position, orientation);
            }
            gateSystem.jump_in(@object, gateObject, position, orientation);
            return 0;
        }

        public static int Relocate(uint @object, uint system, in Vector position, in Matrix3 orientation)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = null;
            StarSystem? from = null;
            if (!FindLiveObject(@object, ref found, ref from))
            {
                return -2;
            }

            StarSystem? to = (system & ID_MASK) != 0 ? FindStarSystem(system) : null;

            PhySys.CreateParms parms = new();
            if (from == null)
            {
                TakeHomelessObject(found, parms);
            }
            else if (to != from)
            {
                from.remove_ship(found, parms);
            }

            if (to == null)
            {
                AddHomelessObject(found, parms);
            }
            else if (to != from)
            {
                to.add_ship(found, parms, position, orientation);
                CShip? ship = CObjectCast<CShip>(found);
                if (ship != null)
                {
                    ship.set_control_exclusion(0);
                }
            }
            else
            {
                found.CBase_state.cobj.beam_object(position, orientation, false);
            }
            return 0;
        }

        public static int Launch(uint ship, uint from, int dock)
        {
            if ((ship & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? @object = null;
            StarSystem? system = null;
            if (!FindLiveObject(ship, ref @object, ref system))
            {
                return -2;
            }

            GameObject? @base = null;
            StarSystem? baseSystem = null;
            if (!FindLiveObject(from, ref @base, ref baseSystem))
            {
                return -3;
            }

            if (baseSystem != system)
            {
                PhySys.CreateParms parms = new();
                if (system == null)
                {
                    TakeHomelessObject(@object, parms);
                }
                else
                {
                    system.remove_ship(@object, parms);
                }

                Matrix3 orientation = default;
                orientation = Matrix3.Identity;
                baseSystem.add_ship(@object, parms, new Vector(0.0f, 0.0f, 0.0f), orientation);
            }

            baseSystem.launch(@object as Ship, @base as EqObj, dock);
            return 0;
        }

        public static int DockRequest(uint ship, uint target)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return 0;
            }
            return @object.request_event(REQUEST_DOCK, target, DOCK_REQUEST_PARAM, 1, null);
        }

        public static int Dock(uint ship, uint target, int dock, DOCK_HOST_RESPONSE response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return -4;
            }

            int result = -2;
            GameObject? @object = LiveObject(ship);
            if (@object != null)
            {
                Ship? shipObject = @object as Ship;
                if (shipObject != null && shipObject.requestPending)
                {
                    shipObject.request_response(REQUEST_DOCK, (uint)response, (uint)dock);
                    result = 0;
                }

                Pub.SpaceObj.EQInfo lights = new();
                lights.type = (int)EquipmentRequest.EQ_LIGHTS;
                lights.activate = (int)response == 4 || (int)response == 3;
                lights.unknown08 = 0;
                ActivateEquipment(ship, lights);

                if ((int)response == 3)
                {
                    return result;
                }

                CShip? cship = CObjectCast<CShip>(@object);
                if (cship != null)
                {
                    foreach (var watcher in cship.followers)
                    {
                        IObjRW? follower = watcher.get();
                        IBehaviorManager? behavior = follower != null ? GetBehaviorManager(follower) : null;
                        IObjRW? host = behavior != null ? GetObjRW(target) : null;
                        if (host != null)
                        {
                            DockMessage message = new();
                            message.ship = ship;
                            message.target = target;
                            host.get_type(ref message.targetType);
                            message.docking = dock != -1;

                            FormationEvent formation = new();
                            formation.value = (int)message.target;
                            formation.flags = message.targetType;
                            formation.leader = message.ship;
                            formation.flag = message.docking;

                            BehaviorEvent notify = new();
                            notify.type = BEHAVIOR_MSG_DOCK;
                            notify.data = formation;
                            behavior.receive(notify);
                        }
                    }
                }
            }

            if ((int)response == 3)
            {
                return result;
            }

            EqObj? host1 = LiveObject(target) as EqObj;
            if (host1 == null)
            {
                return -3;
            }

            if (dock >= 0)
            {
                host1.add_docking(dock, ship);
            }
            else
            {
                host1.remove_docking(dock, ship);
            }
            return 0;
        }

        public static int InstantDock(uint ship, uint target, int dock)
        {
            if ((ship & ID_MASK) == 0 || (target & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? @object = LiveObject(ship);
            if (@object == null)
            {
                return -2;
            }

            Ship? shipObject = @object as Ship;
            if (shipObject == null)
            {
                return -2;
            }

            GameObject? hostObject = null;
            StarSystem? system = null;
            FindLiveObject(target, ref hostObject, ref system);

            EqObj? host = hostObject as EqObj;
            if (host == null)
            {
                return -2;
            }

            uint type = host.get_object_type();
            if (type == (type & OBJ_GATES))
            {
                system.jump_out(shipObject, host);
                return -2;
            }

            CEqObj? eqobj = host.ceqobj();
            if ((uint)dock >= (uint)eqobj.eqobjarch().dockInfo.size())
            {
                return -2;
            }
            int dockType = eqobj.eqobjarch().dockInfo[dock].type;
            bool lands = !(dockType == 3 || dockType == 4 || dockType == 5);
            system.queue_dock(shipObject, host, eqobj.dockTarget, lands);
            return -2;
        }

        public static int FormationResponse(uint ship, FORMATION_RTYPE response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return -4;
            }

            Ship? @object = LiveObject(ship) as Ship;
            if (@object == null)
            {
                return -2;
            }
            @object.request_response(REQUEST_FORMATION, (uint)response, 0);
            return 0;
        }

        public static int LaneResponse(uint ship, int response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return -4;
            }

            Ship? @object = LiveObject(ship) as Ship;
            if (@object == null)
            {
                return -2;
            }
            @object.request_response(REQUEST_LANE, (uint)response, 0);
            return 0;
        }

        public static int GetRelativeHealth(uint @object, ref float health)
        {
            health = 0.0f;
            if (@object == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            found.get_status(ref health);
            return 0;
        }

        public static int SetRelativeHealth(uint @object, float health)
        {
            if (health < 0.0f || health > 1.0f || @object == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }
            found.set_relative_health(health);
            return 0;
        }

        public static int GetHealth(uint @object, ref float hit_pts, ref float max_hit_pts)
        {
            max_hit_pts = 0.0f;
            hit_pts = 0.0f;
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            found.get_status(ref hit_pts, ref max_hit_pts);
            return 0;
        }

        public static int GetShieldHealth(uint @object, ref float health, ref float max_health, ref bool online)
        {
            if ((@object & ID_MASK) == 0)
            {
                return -4;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return -2;
            }
            found.get_shield_status(ref health, ref max_health, ref online);
            return 0;
        }

        public static int GetTradelaneNextAndPrev(uint ring, ref uint next, ref uint prev)
        {
            if ((ring & ID_MASK) == 0)
            {
                return -4;
            }

            GameObject? found = LiveObject(ring);
            if (found == null)
            {
                return -2;
            }

            CSolar? solar = CObjectCast<CSolar>(found);
            if (solar == null)
            {
                return -1;
            }
            next = solar.nextRing;
            prev = solar.prevRing;
            return 0;
        }

        public static int LightFuse(uint @object, string? fuse, float delay)
        {
            if (@object == 0)
            {
                return -4;
            }

            GameObject? live = LiveObject(@object);
            if (CObjectCast<CEqObj>(live) == null)
            {
                return -2;
            }
            EqObj found = (EqObj)live;
            return found.light_fuse(0, new ID_String(fuse), SUBOBJ_ID_NONE, delay, -1.0f) ? 0 : -4;
        }
    }
}

public static partial class Pub
{
    public static partial class System
    {
        public static int LoadSystem(uint system)
        {
            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return -1;
            }

            starSystem.enter(0);
            return 0;
        }

        public static int ScanObjects(uint system, global::System.Span<uint> objects, uint max_objects, in Vector position, float radius, uint types, ref uint count)
        {
            count = 0;
            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return -2;
            }
            count = starSystem.find_objects(objects, max_objects, position, radius, types);
            return 0;
        }

        public static int EnumerateZones(uint system, Pub.System.ZoneEnumerator enumerator)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }

            string file = "";
            Universe.get_filename(ref file, universeSystem.get_file());
            using INI_Reader ini = new();
            if (!ini.open(file, false))
            {
                return -2;
            }

            foreach (var zone in universeSystem.get_zones())
            {
                ini.set_state(zone.state);
                enumerator.zone(zone.zone.get_id(), ini);
            }
            return 0;
        }

        public static int EnumerateConnections(uint system, Pub.System.ConnectionEnumerator enumerator, ConnectionType type)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }

            int count = universeSystem.get_connection_count();
            for (int i = 0; i < count; i++)
            {
                Universe.ISystem.Connection connection = new();
                universeSystem.get_connection(i, connection);
                if (type != 0 && ((int)type > 2 || connection.type != (int)type))
                {
                    continue;
                }
                if (enumerator.count >= (uint)enumerator.@object.Length)
                {
                    break;
                }

                enumerator.system[enumerator.count] = connection.@object;
                enumerator.destination[enumerator.count] = connection.destination;
                enumerator.@object[enumerator.count] = connection.gate;
                enumerator.position[enumerator.count] = connection.position;
                enumerator.count++;
            }
            return 0;
        }

        public static int Find(uint system, string? nickname, ref uint @object)
        {
            if (nickname == null || nickname.Length == 0 || (system & ID_MASK) == 0)
            {
                return -4;
            }

            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return -2;
            }

            GameObject? found = starSystem.find_solar(CreateID(nickname));
            if (found == null)
            {
                return -3;
            }
            @object = found.get_id();
            return 0;
        }

        public static int EnumerateObjects(uint system, Pub.System.SysObjEnumerator enumerator)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }

            int count = (int)universeSystem.get_object_count();
            for (int i = 0; i < count; i++)
            {
                Universe.ISystem.Object @object = new();
                universeSystem.get_object(i, @object);

                Pub.System.SysObj info = new();
                info.nickname = @object.nickname;
                info.position = @object.position;
                info.archID = @object.archID;
                info.idsName = @object.idsName;
                info.idsInfo = @object.idsInfo;
                info.reputation = @object.reputation;
                info.dockWith = @object.dockWith;
                info.gotoSystem = @object.gotoSystem;
                info.system = system;
                if (!enumerator.Invoke(info))
                {
                    break;
                }
            }
            return 0;
        }

        public static int InZones(uint system, in Vector position, float radius, global::System.Span<uint> zones, uint max_zones, ref uint count)
        {
            count = 0;
            if (radius < 0.0f)
            {
                return -4;
            }

            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }

            Geometry.Sphere sphere = new(position, radius);
            ISpatialPartition.Result_2048 found = new();
            universeSystem.get_zone_tree().query(sphere, found);
            for (uint i = 0; i < found.count && count < max_zones; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (!SphereCull(sphere, zone))
                {
                    zones[(int)count++] = zone.get_id();
                }
            }
            return 0;
        }

        public static int InZones(uint system, in Transform eye, float fov, float near_plane, float far_plane, global::System.Span<uint> zones, uint max_zones, ref uint count)
        {
            count = 0;
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }

            Geometry.Frustum frustum = new(eye, fov, near_plane, far_plane);
            ISpatialPartition.Result_2048 found = new();
            universeSystem.get_zone_tree().query(frustum, found);
            for (uint i = 0; i < found.count && count < max_zones; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (!FrustumCull(frustum, zone))
                {
                    zones[(int)count++] = zone.get_id();
                }
            }
            return 0;
        }

        public static int GetNestedProperties(uint system, in Vector position, ref uint properties)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }
            properties = universeSystem.get_nested_properties(new Geometry.Sphere(position, 0.0f));
            return 0;
        }

        public static int GetName(uint system, ref uint name)
        {
            name = 0;
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return -2;
            }
            name = universeSystem.get_name();
            return 0;
        }
    }
}

public static partial class Pub
{
    public static partial class Zone
    {
        public static bool VerifyId(uint zone)
        {
            return Universe.get_zone(zone) != null;
        }

        public static uint GetId(uint system, string? nickname)
        {
            Universe.IZone? zone = Universe.get_zone(system, nickname);
            return zone != null ? zone.get_id() : 0;
        }

        public static uint GetSystem(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_system() : 0;
        }

        public static int GetPopulation(uint zone, ref weighted_vector<uint>? population)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                population = null;
                return -2;
            }
            population = found.get_population();
            return 0;
        }

        public static Vector GetPos(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_position() : new Vector(0.0f, 0.0f, 0.0f);
        }

        public static int GetOrientation(uint zone, ref Matrix3 orientation)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return -2;
            }
            orientation = found.get_orientation();
            return 0;
        }

        public static float GetRadius(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_radius() : 0.0f;
        }

        public static int GetSize(uint zone, ref Vector size)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return -2;
            }
            size = found.get_size();
            return 0;
        }

        public static int GetShape(uint zone, ref ZoneShape shape)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                shape = (ZoneShape)0;
                return -2;
            }
            shape = found.get_shape();
            return 0;
        }

        public static float ClassifyPoint(uint zone, in Vector position)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.classify_point(position) : 1.0f;
        }

        public static bool InZone(uint zone, in Vector position, float radius)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null && found.in_zone(position, radius);
        }

        public static float GetDistance(uint zone, in Vector position)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_distance(position) : 0.0f;
        }

        public static bool Intersect(uint zone, in Vector from, in Vector to, ref Vector intersection)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null && found.intersect(from, to, ref intersection);
        }

        public static int GetProperties(uint zone, ref uint properties)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return -2;
            }
            properties = found.get_properties();
            return 0;
        }

        public static int GetLootableInfo(uint zone, ref ID_String loot, ref ID_String crate, ref int difficulty, ref int min_count, ref int max_count)
        {
            loot.clear();
            crate.clear();
            max_count = 0;
            min_count = 0;
            difficulty = 0;

            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return -2;
            }

            CmnAsteroid.LootableZone? lootable = found.get_lootable();
            if (lootable != null)
            {
                loot = lootable.asteroidLootCommodity;
                crate = lootable.dynamicLootCommodity;
                difficulty = lootable.asteroidLootDifficulty;
                min_count = lootable.asteroidLootCountMin;
                max_count = lootable.asteroidLootCountMax;
            }
            return 0;
        }

        public static int GetName(uint zone, ref uint name)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return -2;
            }
            name = found.get_name();
            return 0;
        }
    }
}

public static partial class Pub
{
    public static partial class Phantom
    {
        public static int Create(uint system, in Vector size, in Vector position, in Matrix3 orientation, uint types, ref object? phantom)
        {
            if (phantomsUpdating)
            {
                return -5;
            }
            if (size.X <= 0.0f || size.Y <= 0.0f || size.Z <= 0.0f || (system & ID_MASK) == 0)
            {
                return -4;
            }

            global::Liberty.Game.Server.Phantom.Listener listener = new();
            PhySys.PhantomParms parms = new();
            parms.position = position;
            parms.system = system;
            parms.unmoveable = true;
            parms.orientation = orientation;
            parms.callback = listener;
            listener.types = types;
            listener.system = system;
            PhySys.CreatePhantom(parms, size, ref listener.phantom);
            phantom = listener;
            phantoms.push_back(listener);
            return 0;
        }

        public static int Create(uint system, float radius, in Vector position, uint types, ref object? phantom)
        {
            if (phantomsUpdating)
            {
                return -5;
            }
            if (radius <= 0.0f || (system & ID_MASK) == 0)
            {
                return -4;
            }

            global::Liberty.Game.Server.Phantom.Listener listener = new();
            PhySys.PhantomParms parms = new();
            parms.position = position;
            parms.system = system;
            parms.unmoveable = true;
            parms.callback = listener;
            listener.types = types;
            listener.system = system;
            PhySys.CreatePhantom(parms, radius, ref listener.phantom);
            phantom = listener;
            phantoms.push_back(listener);
            return 0;
        }

        public static int Destroy(object? phantom)
        {
            if (phantomsUpdating)
            {
                return -5;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return -2;
            }

            PhySys.DestroyPhantom(it.Value.phantom);
            phantoms.erase(it);
            return 0;
        }

        public static int SetActive(object? phantom, bool active)
        {
            if (phantomsUpdating)
            {
                return -5;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return -2;
            }
            PhySys.SetCollisionStatePhantom(it.Value.phantom, active);
            return 0;
        }

        public static int Attach(uint @object, object? phantom)
        {
            if (phantomsUpdating)
            {
                return -5;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return -2;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return -3;
            }
            return PhySys.AttachPhantom(found.CBase_state.cobj, it.Value.phantom) == 0 ? 0 : -1;
        }

        public static int Detach(object? phantom)
        {
            if (phantomsUpdating)
            {
                return -5;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return -2;
            }
            return PhySys.DetachPhantom(it.Value.phantom) == 0 ? 0 : -1;
        }
    }
}

internal static partial class pubSpace_cpp
{
    internal const uint DOCK_REQUEST_PARAM = 0;
    internal const float EVERYWHERE = -1.0f;

    public enum EquipmentRequest
    {
        EQ_CRUISE = 0,
        EQ_SCAN = 1,
        EQ_CLOAK = 2,
        EQ_LIGHTS = 3,
    }

    public partial class DockMessage
    {
        public uint target;
        public uint targetType;
        public uint ship;
        public bool docking;
    }

    internal static GameObject? LiveObject(uint id)
    {
        return (GameObject?)GetObjRW(id);
    }

    internal static StdList<Phantom.Listener?>.Iterator FindPhantom(object? handle)
    {
        return Std.find_if(phantoms.begin(), phantoms.end(), listener => object.ReferenceEquals(listener, handle));
    }
}
