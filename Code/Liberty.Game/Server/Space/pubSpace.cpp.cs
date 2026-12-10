
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubSpace_cpp;

public static partial class Pub
{
    public static partial class SpaceObj
    {
        public static void Create(ref uint ship, Pub.SpaceObj.ShipInfo info)
        {
            CFLIDMaker? ids = CFLIDMaker.GetInstance();
            if (ids == null)
            {
                SERVER_ERROR("Server/Space/pubSpace.cpp", 94, "%s", "Failed to grab instance of global ID maker.\n");
                return;
            }

            StarSystem? system = FindStarSystem(info.system);
            if (system == null)
            {
                return;
            }

            Archetype.Ship? archetype = Archetype.GetShip(info.archID);
            Loadout.Map? loadout = info.loadout != 0 ? Loadout.Get(info.loadout) : null;
            if (archetype == null || (info.loadout != 0 && loadout == null))
            {
                return;
            }

            NewShipInfo create = new();
            create.flaggedClient = info.flaggedClient;
            create.info.costume = info.costume;
            create.info.voiceID = info.voiceID;
            create.info.vibe = info.vibe;
            create.info.rank = info.rank;
            create.info.archID = info.archID;
            create.info.pos = info.position;
            create.info.orientation = new Quaternion(info.orientation);
            create.info.velocity = info.velocity;
            create.info.angularVelocity = info.angularVelocity;
            create.info.loadout = info.loadout;
            create.info.@base = info.@base;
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
                return;
            }

            create.info.id = ids.AllocateObjectID();
            system.create_ship(create);
            if ((create.info.id & ID_MASK) == 0)
            {
                return;
            }
            ship = create.info.id;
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
            create.info.loadout = info.loadout;
            archetype.get_undamaged_collision_group_list(create.info.collisionGroups);
            create.visit = info.visit;
            create.flaggedClient = info.flaggedClient;
            create.info.dynamic = true;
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
            launch.flaggedClient = info.flaggedClient;
            system.create_loot(info.owner, LOOT_CONTENT, [launch], 1);
            return 0;
        }

        public static void Destroy(uint @object, DestroyType type)
        {
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system))
            {
                return;
            }

            if (system == null)
            {
                DestroyHomelessObject(found);
                return;
            }

            found.object_destroyed(type, 0);
        }

        public static void SetInvincible(uint @object, bool invincible, bool from_players, float min_health)
        {
            if (invincible)
            {
                SetInvincible2(@object, true, !from_players, min_health);
                return;
            }
            SetInvincible2(@object, false, false, 1.0f);
        }

        public static void SetInvincible2(uint @object, bool invincible, bool from_players, float min_health)
        {
            if (@object == 0)
            {
                return;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindLiveObject(@object, ref found, ref system) || system == null)
            {
                return;
            }

            Invulnerability invulnerability = default;
            invulnerability.id = 3;
            invulnerability.playerProof = from_players;
            invulnerability.invulnerable = invincible;
            invulnerability.maxHitPtsLoss = min_health;
            found.set_invulnerability(invulnerability);
        }

        public static int ExistsAndAlive(uint @object)
        {
            return (@object & ID_MASK) != 0 && GetObjRW(@object) != null ? 0 : -2;
        }

        public static void DrainShields(uint @object)
        {
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return;
            }
            if (CObjectCast<CEqObj>(found) == null)
            {
                return;
            }

            EqObj eqobj = (EqObj)found;
            DamageList damage = new();
            damage.set_cause(DC_DRAIN_SHIELDS);
            eqobj.destroy_shields(damage);
            eqobj.apply_damage_list(damage);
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

        public static void GetSystem(uint @object, ref uint system)
        {
            system = 0;
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = null;
            StarSystem? starSystem = null;
            if (!FindLiveObject(@object, ref found, ref starSystem))
            {
                return;
            }
            system = starSystem != null ? starSystem.get_id() : 0;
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

        public static void GetBurnRadius(uint @object, ref float radius, ref Vector center)
        {
            radius = 0.0f;
            center = new Vector(0.0f, 0.0f, 0.0f);
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return;
            }
            center = found.get_position();
            found.get_atmosphere_range(ref radius);
        }

        public static void GetTarget(uint @object, ref uint target)
        {
            target = 0;
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return;
            }

            CShip? ship = CObjectCast<CShip>(found);
            if (ship == null)
            {
                return;
            }

            IObjRW? shipTarget = ship.get_target();
            target = shipTarget != null ? shipTarget.get_id() : 0;
        }

        public static void GetVoiceID(uint @object, ref uint voice)
        {
            if (@object == 0)
            {
                return;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindObject(@object, ref found, ref system) || system == null)
            {
                return;
            }

            GameObject? live = LiveObject(@object);
            if (live == null)
            {
                return;
            }

            CEqObj? eqobj = CObjectCast<CEqObj>(live);
            if (eqobj == null)
            {
                return;
            }
            voice = eqobj.voiceID;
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

        public static void JettisonEquipment(uint @object, ushort id, int count)
        {
            GameObject? found = FindGameObject(@object);
            if (found == null)
            {
                return;
            }
            found.jettison_cargo(id, (uint)count, 0);
        }

        public static void ActivateEquipment(uint @object, Pub.SpaceObj.EQInfo? info)
        {
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = FindGameObject(@object);
            if (found == null)
            {
                return;
            }

            switch (info.type)
            {
                case (int)EquipmentRequest.EQ_SCAN:
                    {
                        Pub.SpaceObj.EQScanInfo scan = (Pub.SpaceObj.EQScanInfo)info;
                        if (scan.target != 0)
                        {
                            IObjRW? target = GetObjRW(scan.target);
                            if (target == null)
                            {
                                return;
                            }
                            found.scan_cargo(target, scan.cargo);
                            return;
                        }
                    }
                    break;

                case (int)EquipmentRequest.EQ_CLOAK:
                    {
                        CEqObj? eqobj = CObjectCast<CEqObj>(found);
                        if (eqobj == null)
                        {
                            return;
                        }

                        CEquip? equip = eqobj.equipManager.FindFirst(EQUIP_CLOAK);
                        if (equip == null)
                        {
                            return;
                        }
                        found.toggle_item(equip.GetID(), info.activate, 0);
                        return;
                    }

                case (int)EquipmentRequest.EQ_LIGHTS:
                    {
                        CEqObj? eqobj = CObjectCast<CEqObj>(found);
                        if (eqobj == null)
                        {
                            return;
                        }

                        CEquipTraverser traverser = new((int)EQUIP_LIGHT);
                        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
                        {
                            if (((CELightEquip)equip).LightArch().dockingLight)
                            {
                                found.toggle_item(equip.GetID(), info.activate, 0);
                            }
                        }
                        return;
                    }
            }
        }

        public static void GetCargoSpaceOccupied(uint @object, ref uint volume)
        {
            volume = 0;
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return;
            }

            CShip? ship = CObjectCast<CShip>(found);
            if (ship == null)
            {
                return;
            }
            volume = (uint)FloatToInt(ship.shiparch().holdSize - ship.get_cargo_hold_remaining());
        }

        public static int GetScannerRange(uint @object, ref int cargo_scan)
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

            cargo_scan = FloatToInt(scanner.GetCargoScanRange());
            return 0;
        }

        public static void GetDockingTarget(uint @object, ref uint target)
        {
            target = 0;
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return;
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

        public static void GetArchetypeID(uint good, ref uint arch_id)
        {
            arch_id = Good2Arch(good);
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

        public static void RequestSpaceScript(uint @object, in Vector position, int kind, uint client, string? script)
        {
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            FLPACKET_REQUESTSPACESCRIPT info = new();
            info.@object = @object;
            info.position = position;
            info.kind = kind;
            string text = info.script;
            CopyTruncated(ref text, 260, script);
            info.script = text;
            pClient.Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(client, info);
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

        public static void IsPosEmpty(uint system, in Vector position, float radius, ref bool empty)
        {
            empty = true;
            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return;
            }

            uint[] ids = new uint[1024];
            if (starSystem.find_objects(ids, 1024, position, radius, OBJ_ALL) != 0)
            {
                empty = false;
                return;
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
        }

        public static void JumpIn(uint ship, uint gate)
        {
            if ((ship & ID_MASK) == 0)
            {
                return;
            }

            GameObject? @object = null;
            StarSystem? system = null;
            if (!FindLiveObject(ship, ref @object, ref system))
            {
                return;
            }

            GameObject? gateObject = null;
            StarSystem? gateSystem = null;
            if (!FindLiveObject(gate, ref gateObject, ref gateSystem) || CObjectCast<CSolar>(gateObject) == null)
            {
                return;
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
            ((Solar)gateObject).get_arrival_point(ref position, ref orientation);

            if (gateSystem != system)
            {
                gateSystem.add_ship(@object, parms, position, orientation);
            }
            gateSystem.jump_in(@object, gateObject, position, orientation);
        }

        public static void Relocate(uint @object, uint system, in Vector position, in Matrix3 orientation)
        {
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            GameObject? found = null;
            StarSystem? from = null;
            if (!FindLiveObject(@object, ref found, ref from))
            {
                return;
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
        }

        public static void Launch(uint ship, uint from, int dock)
        {
            if ((ship & ID_MASK) == 0)
            {
                return;
            }

            GameObject? @object = null;
            StarSystem? system = null;
            if (!FindLiveObject(ship, ref @object, ref system))
            {
                return;
            }

            GameObject? @base = null;
            StarSystem? baseSystem = null;
            if (!FindLiveObject(from, ref @base, ref baseSystem))
            {
                return;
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
        }

        public static void DockRequest(uint ship, uint target)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }
            @object.request_event(REQUEST_DOCK, target, DOCK_REQUEST_PARAM, 1, null);
        }

        public static void Dock(uint ship, uint target, int dock, DOCK_HOST_RESPONSE response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return;
            }

            GameObject? @object = LiveObject(ship);
            if (@object != null)
            {
                Ship? shipObject = @object as Ship;
                if (shipObject != null && shipObject.requestPending)
                {
                    shipObject.request_response(REQUEST_DOCK, (uint)response, (uint)dock);
                }

                Pub.SpaceObj.EQInfo lights = new();
                lights.type = (int)EquipmentRequest.EQ_LIGHTS;
                lights.activate = (int)response == 4 || (int)response == 3;
                ActivateEquipment(ship, lights);

                if ((int)response == 3)
                {
                    return;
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
                            host.get_type(ref message.targetType);
                            message.docking = dock != -1;

                            FormationEvent formation = new();
                            formation.targetType = message.targetType;
                            formation.leader = message.ship;
                            formation.docking = message.docking;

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
                return;
            }

            EqObj? host1 = LiveObject(target) as EqObj;
            if (host1 == null)
            {
                return;
            }

            if (dock >= 0)
            {
                host1.add_docking(dock, ship);
            }
            else
            {
                host1.remove_docking(dock, ship);
            }
        }

        public static void FormationResponse(uint ship, FORMATION_RTYPE response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return;
            }

            Ship? @object = LiveObject(ship) as Ship;
            if (@object == null)
            {
                return;
            }
            @object.request_response(REQUEST_FORMATION, (uint)response, 0);
        }

        public static void LaneResponse(uint ship, int response)
        {
            if ((ship & ID_MASK) == 0)
            {
                return;
            }

            Ship? @object = LiveObject(ship) as Ship;
            if (@object == null)
            {
                return;
            }
            @object.request_response(REQUEST_LANE, (uint)response, 0);
        }

        public static void GetRelativeHealth(uint @object, ref float health)
        {
            health = 0.0f;
            if (@object == 0)
            {
                return;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return;
            }
            found.get_status(ref health);
        }

        public static void SetRelativeHealth(uint @object, float health)
        {
            if (health < 0.0f || health > 1.0f || @object == 0)
            {
                return;
            }

            GameObject? found = LiveObject(@object);
            if (found == null)
            {
                return;
            }
            found.set_relative_health(health);
        }

        public static void GetHealth(uint @object, ref float hit_pts, ref float max_hit_pts)
        {
            max_hit_pts = 0.0f;
            hit_pts = 0.0f;
            if ((@object & ID_MASK) == 0)
            {
                return;
            }

            IObjRW? found = GetObjRW(@object);
            if (found == null)
            {
                return;
            }
            found.get_status(ref hit_pts, ref max_hit_pts);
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

        public static void LightFuse(uint @object, string? fuse, float delay)
        {
            if (@object == 0)
            {
                return;
            }

            GameObject? live = LiveObject(@object);
            if (CObjectCast<CEqObj>(live) == null)
            {
                return;
            }
            EqObj found = (EqObj)live;
            found.light_fuse(0, new ID_String(fuse), SUBOBJ_ID_NONE, delay, -1.0f);
        }
    }
}

public static partial class Pub
{
    public static partial class System
    {
        public static void ScanObjects(uint system, global::System.Span<uint> objects, uint max_objects, in Vector position, float radius, uint types, ref uint count)
        {
            count = 0;
            StarSystem? starSystem = FindStarSystem(system);
            if (starSystem == null)
            {
                return;
            }
            count = starSystem.find_objects(objects, max_objects, position, radius, types);
        }

        public static void EnumerateZones(uint system, Pub.System.ZoneEnumerator enumerator)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return;
            }

            string file = "";
            Universe.get_filename(ref file, universeSystem.get_file());
            INI_Reader ini = new();
            if (!ini.open(file, false))
            {
                return;
            }

            foreach (var zone in universeSystem.get_zones())
            {
                ini.set_state(zone.state);
                enumerator.zone(zone.zone.get_id(), ini);
            }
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
                enumerator.@object[enumerator.count] = connection.gate;
                enumerator.position[enumerator.count] = connection.position;
                enumerator.count++;
            }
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
                info.dockWith = @object.dockWith;
                if (!enumerator.Invoke(info))
                {
                    break;
                }
            }
            return 0;
        }

        public static void InZones(uint system, in Vector position, float radius, global::System.Span<uint> zones, uint max_zones, ref uint count)
        {
            count = 0;
            if (radius < 0.0f)
            {
                return;
            }

            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return;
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
        }

        public static void InZones(uint system, in Transform eye, float fov, float near_plane, float far_plane, global::System.Span<uint> zones, uint max_zones, ref uint count)
        {
            count = 0;
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return;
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
        }

        public static void GetNestedProperties(uint system, in Vector position, ref uint properties)
        {
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return;
            }
            properties = universeSystem.get_nested_properties(new Geometry.Sphere(position, 0.0f));
        }

        public static void GetName(uint system, ref uint name)
        {
            name = 0;
            Universe.ISystem? universeSystem = Universe.get_system(system);
            if (universeSystem == null)
            {
                return;
            }
            name = universeSystem.get_name();
        }
    }
}

public static partial class Pub
{
    public static partial class Zone
    {
        public static uint GetSystem(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_system() : 0;
        }

        public static void GetPopulation(uint zone, ref weighted_vector<uint>? population)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                population = null;
                return;
            }
            population = found.get_population();
        }

        public static Vector GetPos(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_position() : new Vector(0.0f, 0.0f, 0.0f);
        }

        public static void GetOrientation(uint zone, ref Matrix3 orientation)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return;
            }
            orientation = found.get_orientation();
        }

        public static float GetRadius(uint zone)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_radius() : 0.0f;
        }

        public static void GetSize(uint zone, ref Vector size)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return;
            }
            size = found.get_size();
        }

        public static void GetShape(uint zone, ref ZoneShape shape)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                shape = (ZoneShape)0;
                return;
            }
            shape = found.get_shape();
        }

        public static float ClassifyPoint(uint zone, in Vector position)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.classify_point(position) : 1.0f;
        }

        public static float GetDistance(uint zone, in Vector position)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            return found != null ? found.get_distance(position) : 0.0f;
        }

        public static void GetProperties(uint zone, ref uint properties)
        {
            Universe.IZone? found = Universe.get_zone(zone);
            if (found == null)
            {
                return;
            }
            properties = found.get_properties();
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
        public static void Create(uint system, float radius, in Vector position, uint types, ref object? phantom)
        {
            if (phantomsUpdating)
            {
                return;
            }
            if (radius <= 0.0f || (system & ID_MASK) == 0)
            {
                return;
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
        }

        public static void Destroy(object? phantom)
        {
            if (phantomsUpdating)
            {
                return;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return;
            }

            PhySys.DestroyPhantom(it.Value.phantom);
            phantoms.erase(it);
        }

        public static void SetActive(object? phantom, bool active)
        {
            if (phantomsUpdating)
            {
                return;
            }

            var it = FindPhantom(phantom);
            if (it == phantoms.end())
            {
                return;
            }
            PhySys.SetCollisionStatePhantom(it.Value.phantom, active);
        }
    }
}

internal static partial class pubSpace_cpp
{
    internal const uint DOCK_REQUEST_PARAM = 0;
    internal const float EVERYWHERE = -1.0f;

    public enum EquipmentRequest
    {
        EQ_SCAN = 1,
        EQ_CLOAK = 2,
        EQ_LIGHTS = 3,
    }

    public partial class DockMessage
    {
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
