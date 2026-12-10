
namespace Liberty.Client;
using static Liberty.Client.IClientS_cpp;

public partial class IClientImpl
{
    public override void Send_FLPACKET_SERVER_CREATESOLAR(uint client, CSolarCreateInfo info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        Solar solar = new Solar();
        EquipDescVector equipment = EquipmentOf(info);

        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (!solar.find_cobject(info.id))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 201,
                    CFormat.Sprintf("SolarCreate - CObject %d not found.", info.id));
                solar.Delete();
                return;
            }
        }
        else
        {
            Archetype.Solar? arch = Archetype.GetSolar(info.archID);
            arch!.load();
            solar.make_cobject(arch);
            arch.Release();

            CSolar.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = clientObjDB;
            parms.hitPts = (float)info.hitPts;
            parms.@base = info.@base;
            parms.dockBase = info.@base;
            parms.ownerPlayer = 0;
            parms.position = info.pos;
            parms.orientation = new Matrix3(info.orientation);
            parms.vibe = info.vibe;
            parms.voiceID = info.voiceID;
            parms.costume = info.costume;
            parms.equipment.CopyFrom(equipment);
            parms.collisionGroups.CopyFrom(info.collisionGroups);
            parms.destructible = info.destructible;
            parms.dynamic = true;
            parms.nickname.id = parms.id;
            CSolar.cast(solar)!.init(parms);
        }

        CSolar? csolar = CSolar.cast(solar);
        csolar!.get_archetype()!.cliObj!.load(true);
        ShapeDB_LoadEquipment(equipment, true);
        ShapeDB_HookUpInstanceMaterials(csolar.get_index());
        solar.on_created();
        solar.set_listed(clientID, info.flagged ? 1 : 0);
        ObjDB_Add(solar, false);
        csolar.enable_collisions_r(true);

        GameObject? player = Space_GetPlayer();
        if (global::Liberty.Game.Common.Globals.SinglePlayer() || player == null)
        {
            return;
        }

        Vector solarCenter = solar.get_position();
        float solarRadius = 0.0f;
        solar.get_physical_radius(ref solarRadius, ref solarCenter);
        Vector playerCenter = player.get_position();
        float playerRadius = 0.0f;
        player.get_physical_radius(ref playerRadius, ref playerCenter);

        float distance = playerRadius + solarRadius;
        if ((solarCenter - playerCenter).MagnitudeSquared() < distance * distance)
        {
            Vector position = solarCenter;
            if (solarCenter.Y < playerCenter.Y)
            {
                position.Y = solarCenter.Y + playerRadius + solarRadius;
            }
            else
            {
                position.Y = solarCenter.Y - distance;
            }

            CShip? ship = CShip.cast(player.CBase_state.cobj);
            if (ship != null)
            {
                ship.beam_object(position, player.get_orientation(), false);
            }
        }
    }

    public override void Send_FLPACKET_SERVER_CREATESHIP(uint client, CShipCreateInfo info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        Ship ship = new Ship();
        EquipDescVector equipment = EquipmentOf(info);

        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (!ship.find_cobject(info.id))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 296,
                    CFormat.Sprintf("ShipCreate - CObject %d not found.", info.id));
                ship.Delete();
                return;
            }

            if (info.flagged)
            {
                ship.set_listed(clientID, 1);
            }
        }
        else
        {
            Archetype.Ship? arch = Archetype.GetShip(info.archID);
            arch!.load();
            ship.make_cobject(arch);
            arch.Release();

            CShip.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = info.ownerPlayer;
            parms.hitPts = (float)info.hitPts;
            parms.position = info.pos;
            parms.orientation = new Matrix3(info.orientation);
            parms.velocity = info.velocity;
            parms.angularVelocity = info.angularVelocity;
            parms.vibe = info.vibe;
            parms.rank = info.rank;
            parms.voiceID = info.voiceID;
            parms.costume = info.costume;
            parms.equipment.CopyFrom(equipment);
            parms.collisionGroups.CopyFrom(info.collisionGroups);
            parms.groupName = info.groupName;
            parms.@base = info.@base;
            if (info.flagged)
            {
                parms.flaggedFor = clientID;
            }
            parms.usingTradelane = info.usingTradelane;

            CShip? cship = CShip.cast(ship);
            cship!.init(parms);
            cship.groupID = info.groupID;
            PhySys.RCBegin(cship, info.pos, info.velocity, info.orientation, info.angularVelocity);
        }

        CShip? cship1 = CShip.cast(ship);
        cship1!.get_archetype()!.cliObj!.load(true);
        ShapeDB_LoadEquipment(equipment, true);
        ShapeDB_HookUpInstanceMaterials(cship1.get_index());
        ship.on_created();
        ship.set_listed(clientID, info.flagged ? 1 : 0);
        ObjDB_Add(ship, false);

        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            FmtStr firstName = new();
            FmtStr secondName = new();
            string? name = null;
            Reputation.Vibe.GetName(info.vibe, firstName, secondName, ref name);
            if (secondName.strid != 0)
            {
                string buffer = "";
                secondName.sprintf(ref buffer, 24);
                Reputation.Vibe.SetName(info.vibe, firstName, secondName, buffer);
            }
        }
    }

    public override void Send_FLPACKET_SERVER_CREATELOOT(uint client, FLPACKET_CREATELOOT info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        for (byte i = 0; i < info.count; i++)
        {
            FLPACKET_CREATELOOT_ITEM item = info.items![i];
            Loot loot = new Loot();
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                if (!loot.find_cobject(item.id))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 384,
                        "LootCreate - CObject not found.");
                    loot.Delete();
                    continue;
                }
            }
            else
            {
                Archetype.Equipment? arch = Archetype.GetEquipment(item.archID);
                arch!.load();
                loot.make_cobject(arch);
                arch.Release();

                CLoot.CreateParms parms = new();
                parms.id = item.id;
                parms.objectDB = clientObjDB;
                parms.ownerPlayer = 0;
                parms.hitPts = item.hitPts;
                parms.position = item.position;
                parms.orientation = new Matrix3(item.orientation);
                parms.velocity = item.velocity;
                parms.owner = info.ownerID;
                parms.idsName = item.name;
                parms.contents = Archetype.GetEquipment(item.contentsArchID);
                parms.units = item.units;
                parms.contentsHitPts = item.contentsHitPts;
                parms.canAITractor = true;
                parms.temporary = item.temporary;

                CLoot? cloot = CLoot.cast(loot);
                cloot!.init(parms);
                PhySys.RCBegin(cloot, item.position, item.velocity, item.orientation, new Vector(0.0f, 0.0f, 0.0f));
            }

            CLoot.cast(loot)!.get_archetype()!.cliObj!.load(true);
            ShapeDB_HookUpInstanceMaterials(loot.get_index());
            loot.on_created();
            loot.set_listed(clientID, item.flagged ? 1 : 0);
            ObjDB_Add(loot, false);
        }

        if (info.unknown04 == LOOT_JETTISONED)
        {
            GameObject? @object = ObjDB_FindByID(info.ownerID, (int)OBJDB_SHIP);
            if (@object != null)
            {
                ((Ship)@object).play_jettison_sound();
            }
        }
    }

    public override void Send_FLPACKET_SERVER_CREATEMINE(uint client, FLPACKET_CREATEMINE info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        Mine mine = new Mine();
        bool found = true;
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (!mine.find_cobject(info.id))
            {
                mine.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(info.archID);
            arch!.load();
            mine.make_cobject(arch);
            arch.Release();

            CProjectile.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = info.unknown44;
            parms.position = info.position;
            parms.orientation = new Matrix3(info.orientation);
            parms.velocity = info.velocity;
            parms.angularVelocity = info.angularVelocity;
            parms.owner = info.ownerID;

            CMine? cmine = CMine.cast(mine);
            cmine!.init(parms);
            PhySys.RCBegin(cmine, info.position, info.velocity, info.orientation, info.angularVelocity);
        }

        if (found)
        {
            CMine? cmine1 = CMine.cast(mine);
            cmine1!.get_archetype()!.cliObj!.load(true);
            ShapeDB_HookUpInstanceMaterials(cmine1.get_index());
            mine.on_created();
            ObjDB_Add(mine, false);
        }

        ShowLaunch(info.ownerID, info.launcherID, info.position, info.velocity);
    }

    public override void Send_FLPACKET_SERVER_CREATECOUNTER(uint client, FLPACKET_CREATEMINE info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        CounterMeasure counter = new CounterMeasure();
        bool found = true;
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (!counter.find_cobject(info.id))
            {
                counter.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(info.archID);
            arch!.load();
            counter.make_cobject(arch);
            arch.Release();

            CProjectile.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = info.unknown44;
            parms.position = info.position;
            parms.orientation = new Matrix3(info.orientation);
            parms.velocity = info.velocity;
            parms.angularVelocity = info.angularVelocity;
            parms.owner = info.ownerID;

            CCounterMeasure? ccounter = CCounterMeasure.cast(counter);
            ccounter!.init(parms);
            PhySys.RCBegin(ccounter, info.position, info.velocity, info.orientation, info.angularVelocity);
        }

        if (found)
        {
            CCounterMeasure? ccounter1 = CCounterMeasure.cast(counter);
            ccounter1!.get_archetype()!.cliObj!.load(true);
            ShapeDB_HookUpInstanceMaterials(ccounter1.get_index());
            counter.on_created();
            ObjDB_Add(counter, false);
        }

        ShowLaunch(info.ownerID, info.launcherID, info.position, info.velocity);
    }

    public override void Send_FLPACKET_SERVER_CREATEGUIDED(uint client, FLPACKET_CREATEGUIDED info)
    {
        if (!PhySys.AnyActive())
        {
            return;
        }

        Guided guided = new Guided();
        bool found = true;
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (!guided.find_cobject(info.id))
            {
                guided.Delete();
                found = false;
            }
        }
        else
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(info.archID);
            arch!.load();
            guided.make_cobject(arch);
            arch.Release();

            CGuided.CreateParms parms = new();
            parms.id = info.id;
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = info.unknown2C;
            parms.position = info.position;
            parms.orientation = new Matrix3(info.orientation);
            parms.velocity = new Vector(0.0f, 0.0f, 0.0f);
            parms.angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            parms.owner = info.ownerID;
            parms.target = ObjDB_FindByID(info.targetID, (int)OBJDB_ANY);
            parms.subTarget = info.targetSubObj;

            CGuided? cguided = CGuided.cast(guided);
            cguided!.init(parms);
            PhySys.RCBegin(cguided, info.position, parms.velocity, info.orientation, parms.angularVelocity);
        }

        if (found)
        {
            CGuided.cast(guided)!.get_archetype()!.cliObj!.load(true);
            ShapeDB_HookUpInstanceMaterials(guided.get_index());
            guided.on_created();
            ObjDB_Add(guided, false);
        }

        ShowLaunch(info.ownerID, info.launcherID, info.position, -new Matrix3(info.orientation).GetK());
    }

    public override void Send_FLPACKET_SERVER_DESTROYOBJECT(uint client, FLPACKET_DESTROYOBJECT info)
    {
        GameObject? @object = ObjDB_FindByID(info.unknown00, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        if (Space_IsPlayerShip(info.unknown00))
        {
            if (info.unknown04 == (uint)DestroyType.FUSE)
            {
                Player_ReqHullStatus(0.0f);
            }
            Space_StartDeathView();
        }
        else
        {
            @object.set_owner_player(Space_GetClientID());
            CSimple.cast(@object)!.connect(clientObjDB);
        }

        @object.destroy((DestroyType)info.unknown04);
        if (!global::Liberty.Game.Common.Globals.SinglePlayer() && info.unknown04 == (uint)DestroyType.VANISH)
        {
            ObjDB_Remove(@object);
            @object.Delete();
        }
    }

    public override void Send_FLPACKET_COMMON_UPDATEOBJECT(uint client, SSPObjUpdateInfoSimple info)
    {
        GameObject? @object = ObjDB_FindByID(info.objID, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        PhySys.RCSet(CSimple.cast(@object), info.pos, info.dir, info.timestamp);
        CShip? ship = CShip.cast(@object);
        if (ship != null)
        {
            ship.set_throttle(info.throttle);
            ship.behaviorID = new CEqObj.BehaviorID((byte)info.state);
        }
    }

    public override void Send_FLPACKET_SERVER_DAMAGEOBJECT(uint client, uint @object, DamageList damage)
    {
        GameObject? target = ObjDB_FindByID(@object, (int)OBJDB_ANY);
        if (target == null)
        {
            return;
        }

        target.apply_damage(damage);
        if (!Space_IsPlayerShip(@object))
        {
            return;
        }

        CEqObj? eqobj = CEqObj.cast(target);
        foreach (ref var entry in damage.damageEntries)
        {
            if (SubObjectID.IsEquipID(entry.subObj))
            {
                CEquip? equip = entry.fate == DamageEntry.SubObjFate.SOF_ALIVE ? eqobj!.equipManager.FindByID(entry.subObj) : null;
                EquipDesc desc = new();
                if (equip == null)
                {
                    Player_RemoveItem(0, entry.subObj, -1);
                }
                else if (equip.GetEquipDesc(desc))
                {
                    Player_ModifyItem(desc.get_id(), desc.get_hardpoint(), desc.get_count(), desc.get_status(),
                        desc.is_equipped());
                }
            }
            else if (SubObjectID.IsArchGroupID(entry.subObj))
            {
                CArchGroup? group = eqobj!.archGroupManager.FindByID(entry.subObj);
                if (group != null)
                {
                    Player_SetCollisionGroupHealth(entry.subObj, group.GetRelativeHealth());
                }
            }
            else if (entry.subObj == SUBOBJ_ID_ROOT)
            {
                Player_SetHullStatus(eqobj!.get_relative_health());
            }
        }
    }

    public override void Send_FLPACKET_SERVER_ACTIVATEOBJECT(uint client, FLPACKET_ACTIVATEOBJECT info)
    {
        GameObject? @object = ObjDB_FindByID(info.id, (int)OBJDB_ANY);
        if (@object == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 704,
                "SPObjActivate failed... probably jump-gate in old system closing?\n");
            return;
        }

        if (@object.kind == (int)OBJDB_SOLAR)
        {
            ((Solar)@object).activate_object(info.active, info.index);
        }
        else if (@object.kind == (int)OBJDB_SHIP)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/IClientS.cpp", 714,
                "Combat mode no longer supported! (Ignorable)");
        }
    }

    public override void Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(uint client, FLPACKET_EXPLODEASTEROIDMINE info)
    {
        GameObject? @object = ObjDB_FindByID(info.id, (int)OBJDB_ASTEROID);
        if (@object != null)
        {
            Vector position = @object.CBase_state.cobj!.get_position() + info.position;
            @object.explode(position);
        }
    }

    public override void Send_FLPACKET_SERVER_SETGUIDEDTARGET(uint client, uint arg1, uint arg2, ushort arg3)
    {
    }

    public override void Send_FLPACKET_SERVER_BURNFUSE(uint client, FLPACKET_BURNFUSE info)
    {
        GameObject? @object = ObjDB_FindByID(info.unknown04, (int)OBJDB_ANY);
        if (CEqObj.cast(@object) == null)
        {
            return;
        }

        ID_String fuse = new();
        fuse.id = info.unknown08;
        EquippedObj eqobj = (EquippedObj)@object!;
        if (info.unknown18 != 0)
        {
            eqobj.light_fuse(info.unknown00, fuse, info.unknown0C, info.unknown10, info.unknown14);
        }
        else
        {
            eqobj.unlight_fuse(fuse, info.unknown0C, info.unknown10);
        }
    }

    public override void Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(uint client, uint ship_id, EquipDescVector cargo, byte arg3)
    {
        GameObject? @object = ObjDB_FindByID(ship_id, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        CShip? ship = CShip.cast(@object.CBase_state.cobj);
        if (ship != null)
        {
            ship.sync_cargo(new EquipDescList(cargo));
        }
    }

    public override void Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(uint client, uint @object, EquipDesc item)
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            CEqObj? eqobj = CEqObj.cast(ObjDB_FindByID(@object, (int)OBJDB_ANY));
            if (eqobj != null)
            {
                CEquip? equip = eqobj.equipManager.FindByID(item.get_id());
                if (equip == null)
                {
                    eqobj.add_item(item);
                }
                else if (CECargo.cast(equip) is CECargo cargo)
                {
                    cargo.SetCount((uint)item.get_count());
                    cargo.SetHitPoints(item.get_status() * cargo.EquipArch()!.hitPoints);
                }
            }
        }

        if (!Space_IsPlayerShip(@object))
        {
            return;
        }

        if (Player_FindEquipment(item.get_id()) == null)
        {
            Player_AddItem(0, item);
        }
        else if (item.get_count() > 0)
        {
            Player_ModifyItem(item.get_id(), item.get_hardpoint(), item.get_count(), item.get_status(), false);
        }
        else
        {
            Player_RemoveItem(0, item.get_id(), -1);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_6(uint client, uint ship_id, uint group_id)
    {
        GameObject? @object = ObjDB_FindByID(ship_id, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        CShip? ship = CShip.cast(@object.CBase_state.cobj);
        if (ship != null)
        {
            ship.groupID = group_id;
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_2(uint client, uint ship_id, uint affiliation)
    {
        GameObject? @object = ObjDB_FindByID(ship_id, (int)OBJDB_ANY);
        if (@object != null)
        {
            CEqObj? eqobj = CEqObj.cast(@object.CBase_state.cobj);
            if (eqobj != null)
            {
                Reputation.Vibe.SetAffiliation(eqobj.vibe, affiliation, true);
            }
        }
        else if (playerShip == ship_id)
        {
            Reputation.Vibe.SetAffiliation(Player_GetReputation(), affiliation, true);
        }
    }

    public override void Send_FLPACKET_COMMON_FIREWEAPON(uint client, XFireWeaponInfo info)
    {
        GameObject? @object = ObjDB_FindByID(info.@object, (int)OBJDB_ANY);
        if (@object != null)
        {
            @object.fire_weapons(info.hpIds.data(), (uint)info.hpIds.size(), info.target, 0);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATEEQUIP(uint client, XActivateEquip info)
    {
        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_ANY);
        if (@object != null)
        {
            @object.toggle_item(info.id, info.activate, 0);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATECRUISE(uint client, XActivateCruise info)
    {
        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_SHIP);
        if (@object != null)
        {
            @object.toggle_cruise(info.activate, info.unknown05, 0);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(uint client, XActivateThrusters info)
    {
        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_SHIP);
        if (@object != null)
        {
            @object.toggle_thrusters(info.activate, 0);
        }
    }

    public override void Send_FLPACKET_COMMON_SETTARGET(uint client, XSetTarget info)
    {
        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            @object.set_remote_gun_target(info.slot, info.target, info.subObjID);
        }

        GameObject? target = ObjDB_FindByID(info.target, (int)OBJDB_ANY);
        if (info.slot == SUBOBJ_ID_NONE)
        {
            @object.set_target(target, info.subObjID, 0);
        }
        else
        {
            @object.set_gun_target(info.slot, target, info.subObjID, 0);
        }
    }

    public override void Send_FLPACKET_COMMON_TRACTOROBJECTS(uint client, XTractorObjects info)
    {
        GameObject? ship = ObjDB_FindByID(info.ship, (int)OBJDB_ANY);
        if (ship == null)
        {
            return;
        }

        StdVector<IObjRW?> objects = new();
        foreach (uint id in info.objects)
        {
            GameObject? @object = ObjDB_FindByID(id, (int)OBJDB_ANY);
            if (@object != null)
            {
                objects.push_back(@object);
            }
        }

        if (!objects.empty())
        {
            ship.tractor_objects(info.unknown04, objects, 0);
        }
    }

    public override void Send_FLPACKET_SERVER_ITEMTRACTORED(uint client, FLPACKET_ITEMTRACTORED info)
    {
        GameObject? ship = ObjDB_FindByID(info.ship, (int)OBJDB_SHIP);
        if (ship != null)
        {
            CliTractor? tractor = (CliTractor?)((EquippedObj)ship).get_client_equip(info.tractor);
            if (tractor != null)
            {
                tractor.item_tractored(info.loot, info.count);
            }
        }

        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            CLoot? loot = CLoot.cast(ObjDB_FindByID(info.loot, (int)OBJDB_LOOT));
            if (loot != null)
            {
                loot.units -= info.count;
            }
        }
    }

    public override void Send_FLPACKET_SERVER_USE_ITEM(uint client, FLPACKET_USEITEM info)
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            CEqObj? eqobj = CEqObj.cast(ObjDB_FindByID(info.unknown00, (int)OBJDB_ANY));
            if (eqobj != null)
            {
                CECargo? cargo = CECargo.cast(eqobj.equipManager.FindByID(info.unknown04));
                if (cargo != null)
                {
                    cargo.RemoveFromStack(info.unknown06);
                }
            }
        }

        if (Space_IsPlayerShip(info.unknown00))
        {
            EquipDesc? desc = Player_FindEquipment(info.unknown04);
            if (desc != null)
            {
                Player_RemoveItem((uint)(desc.count > info.unknown06 ? 1 : 0), desc.id, info.unknown06);
            }
        }
    }

    public override void Send_FLPACKET_COMMON_JETTISONCARGO(uint client, XJettisonCargo info)
    {
        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_ANY);
        if (@object != null)
        {
            @object.jettison_cargo(info.slot, info.count, 0);
        }

        if (Space_IsPlayerShip(info.ship))
        {
            Player_RemoveItem(0, info.slot, (int)info.count);
        }
    }

    public override void Send_FLPACKET_COMMON_SET_WEAPON_GROUP(uint client, string groups)
    {
        weaponGroups.set(groups);
    }

    public override void Send_FLPACKET_COMMON_GOTRADELANE(uint client, XGoTradelane info)
    {
        TradelaneEvent data = new();
        data.ring1 = info.ring1;
        data.ring2 = info.ring2;
        data.ship = info.ship;
        data.instant = info.instant;
        data.enter = true;
        TellPlayerBehavior(BEHAVIOR_EVENT_TRADELANE, data);

        GameObject? @object = ObjDB_FindByID(info.ship, (int)OBJDB_SHIP);
        CShip? ship = CShip.cast(@object);
        if (ship != null)
        {
            ship.use_tradelane(true);
        }

        GameObject? ring1 = ObjDB_FindByID(info.ring1, (int)OBJDB_SOLAR);
        GameObject? ring2 = ObjDB_FindByID(info.ring2, (int)OBJDB_SOLAR);
        if (@object != null && ring1 != null && ring2 != null)
        {
            Tradelane_StartTravel(ring1, ring2, @object, info.instant);
        }
    }

    public override void Send_FLPACKET_COMMON_STOPTRADELANE(uint client, uint ship, uint ring1, uint ring2)
    {
        TradelaneEvent data = new();
        data.ship = ship;
        data.ring1 = ring1;
        TellPlayerBehavior(BEHAVIOR_EVENT_TRADELANE, data);

        GameObject? @object = ObjDB_FindByID(ship, (int)OBJDB_SHIP);
        if (@object == null)
        {
            return;
        }

        CShip? cship = CShip.cast(@object);
        if (cship != null)
        {
            cship.use_tradelane(false);
        }
        Tradelane_StopTravel(@object);
    }

    public override void Send_FLPACKET_SERVER_REQUEST_RETURNED(uint client, uint ship, uint type, int response, int param)
    {
        GameObject? @object = ObjDB_FindByID(ship, (int)OBJDB_SHIP);
        if (@object != null)
        {
            ((Ship)@object).request_returned(type, response, param);
        }
    }

    public override void Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(uint client, FLPACKET_SYSTEM_SWITCH_OUT info)
    {
        GameObject? ship = ObjDB_FindByID(info.unknown00, (int)OBJDB_SHIP);
        if (ship == null)
        {
            return;
        }

        GameObject? gate = ObjDB_FindByID(info.unknown04, (int)OBJDB_SOLAR);
        if (gate == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/IClientS.cpp", 1090,
                "No facilitator found for SystemSwitchOut");
            return;
        }
        if (gate.kind != (int)OBJDB_SOLAR)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 1095,
                "SystemSwitchOut, obj is not a Solar?");
        }

        uint type = 0;
        gate.get_type(ref type);

        SwitchOutEvent data = new();
        data.ship = info.unknown00;
        data.gate = info.unknown04;
        data.gateType = type;
        TellPlayerBehavior(BEHAVIOR_EVENT_SWITCH_OUT, data);

        if (ship != Space_GetPlayer())
        {
            ship.set_owner_player(Space_GetClientID());
            CEqObj.cast(ship)!.set_control_exclusion(CEqObj.EXCLUDE_BEHAVIOR);
        }

        if ((type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0)
        {
            ((Ship)ship).jump_out(gate);
        }
        else
        {
            ((Ship)ship).leave_through(gate);
        }
    }

    public override void Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(uint client, FLPACKET_SYSTEM_SWITCH_IN info)
    {
        GameObject? @object = ObjDB_FindByID(info.unknown00, (int)OBJDB_SHIP);
        if (@object == null)
        {
            return;
        }

        Ship ship = (Ship)@object;
        if ((info.unknown04 & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0)
        {
            ship.arrive_through_gate(info.unknown08, new Matrix3(info.unknown14));
        }
        else
        {
            ship.arrive_from_airlock(info.unknown08, new Matrix3(info.unknown14));
        }
    }

    public override void Send_FLPACKET_SERVER_LAND(uint client, FLPACKET_LAND info)
    {
        GameObject? @object = ObjDB_FindByID(info.unknown00, (int)OBJDB_SHIP);
        if (@object == null)
        {
            return;
        }

        GameObject? target = ObjDB_FindByID(info.unknown04, (int)OBJDB_ANY);
        if (target != null)
        {
            if (@object == Space_GetPlayer())
            {
                Space_Landed(CSolar.cast(target)!.get_dock_target());
            }
            else
            {
                @object.set_owner_player(Space_GetClientID());
            }
        }

        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            PhySys.RCEnd(CSimple.cast(@object.CBase_state.cobj));
        }
        ((Ship)@object).land(target, info.unknown08);
    }

    public override void Send_FLPACKET_SERVER_LAUNCH(uint client, FLPACKET_LAUNCH info)
    {
        GameObject? ship = ObjDB_FindByID(info.unknown00, (int)OBJDB_SHIP);
        if (ship == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/IClientS.cpp", 1181,
                CFormat.Sprintf("Launch (): launching object %d not found.", info.unknown00));
            return;
        }

        if (info.unknown04 == 0 || !global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            ship.CBase_state.cobj!.beam_object(info.unknown1C, new Matrix3(info.unknown0C), false);
        }
        if (info.unknown04 != 0)
        {
            ((Ship)ship).launch(ObjDB_FindByID(info.unknown04, (int)OBJDB_ANY), info.unknown08);
        }
        shipLaunched = true;
    }

    public override void Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(uint client, bool response, uint ship)
    {
        createShipAnswered = true;
        createShipResponse = response;
        playerShip = ship;
    }

    public override void Send_FLPACKET_SERVER_FORMATION_UPDATE(uint client, uint ship, ref Vector offset)
    {
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            player.set_formation_leader(ObjDB_FindByID(ship, (int)OBJDB_ANY));
            player.set_formation_offset(offset);
        }
    }

    public override void Send_FLPACKET_SERVER_SETDIRECTIVE(uint client, ref FLPACKET_SETDIRECTIVE info)
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        IBehaviorManager? behavior = ship != null ? ship.get_behavior_interface() : null;
        if (behavior == null)
        {
            return;
        }

        IDirectiveInfo directive = new();
        directive.kind = DIRECTIVE_INFO_BEHAVIOR;
        directive.fireWeapons = 0;
        switch (info.kind)
        {
            case (uint)DirectiveKind.DIRECTIVE_IDLE:
                directive.behavior = BEHAVIOR_IDLE;
                behavior.set_current_directive(directive, null);
                behavior.update_current_behavior_throttle(0.0f);
                behavior.update_current_behavior_cruise(false);
                break;

            case (uint)DirectiveKind.DIRECTIVE_DELAY:
                {
                    directive.behavior = BEHAVIOR_DELAY;
                    Pub.AI.DirectiveDelayOp op = new();
                    op.time = info.unknown0C;
                    behavior.set_current_directive(directive, op);
                }
                break;

            case (uint)DirectiveKind.DIRECTIVE_DOCK:
                {
                    directive.behavior = BEHAVIOR_DOCK;
                    Pub.AI.DirectiveDockOp op = new();
                    op.target = info.unknown10;
                    op.directionRing = info.unknown14;
                    op.useIndex = info.unknown08 != 0;
                    op.index = info.unknown18;
                    op.paceObject = info.unknown1C;
                    op.paceNearDistance = info.unknown20;
                    op.paceFarDistance = info.unknown24;
                    behavior.set_current_directive(directive, op);
                }
                break;

            case (uint)DirectiveKind.DIRECTIVE_GOTO:
                {
                    directive.behavior = BEHAVIOR_GOTO;
                    Pub.AI.DirectiveGotoOp op = new();
                    op.gotoType = (int)info.unknown40;
                    op.position = info.unknown44;
                    op.target = info.unknown50;
                    op.spline.points[0] = info.unknown54;
                    op.spline.points[1] = info.unknown60;
                    op.spline.points[2] = info.unknown6C;
                    op.spline.points[3] = info.unknown78;
                    op.range = info.unknown84;
                    op.thrust = info.unknown88;
                    op.keepMoving = info.unknown8C != 0;
                    op.unknown59 = info.unknown8D != 0;
                    op.forceCruise = info.unknown8E != 0;
                    op.noCruise = info.unknown8F != 0;
                    op.paceObject = info.unknown1C;
                    op.paceNearDistance = info.unknown20;
                    op.paceFarDistance = info.unknown24;
                    op.noAvoidance = info.unknown90 != 0;
                    behavior.set_current_directive(directive, op);
                }
                break;

            case (uint)DirectiveKind.DIRECTIVE_CANCEL:
                {
                    directive.kind = DIRECTIVE_INFO_NONE;
                    directive.behavior = BEHAVIOR_NONE;
                    Pub.AI.DirectiveCancelOp op = new();
                    behavior.set_current_directive(directive, op);
                }
                break;

            case (uint)DirectiveKind.DIRECTIVE_FOLLOW:
                {
                    directive.behavior = BEHAVIOR_FOLLOW;
                    Pub.AI.DirectiveFollowOp op = new();
                    op.target = info.unknown28;
                    op.distance = info.unknown2C;
                    op.offset = info.unknown30;
                    op.maxRange = info.unknown3C;
                    behavior.set_current_directive(directive, op);
                }
                break;
        }
    }

    public override void Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(uint client, FLPACKET_REQUESTSPACESCRIPT info)
    {
        GameObject? @object = ObjDB_FindByID(info.unknown000, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        if (info.unknown114 == 1)
        {
            Space_SetScriptCamera(@object, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Transform>(), info.script);
        }
        else if (info.unknown114 == 2)
        {
            Transform transform = new Transform(info.unknown108);
            Space_SetScriptCamera(@object, transform, info.script);
        }
    }

    public override void Send_FLPACKET_SERVER_SET_CAMERA(uint client, FLPACKET_SETCAMERA info)
    {
        Space_SetStaticCamera(new Transform(new Matrix3(info.unknown0C), info.unknown00));
    }

    public override void Send_FLPACKET_SERVER_REVERT_CAMERA(uint client)
    {
        Space_SetCamera("player");
    }

    public override void Send_FLPACKET_SERVER_SENDCOMM(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int line_count, uint type, float radio_silence, bool global)
    {
        RadioMessage message = new();
        if (line_count > 16)
        {
            line_count = 16;
        }
        message.sender = sender;
        message.receiver = receiver;
        message.voice = voice;
        message.costume = costume;
        message.name = name;
        for (int i = 0; i < line_count; i++)
        {
            message.lines[i] = lines[i];
        }
        message.lineCount = line_count;
        message.type = type;
        message.radioSilence = radio_silence;

        GameObject? player = Space_GetPlayer();
        if (player != null && (player.get_id() == message.sender || player.get_id() == message.receiver))
        {
            radioInboxPlayer.push(message);
        }
        else
        {
            radioInboxOther.push(message);
        }
    }

    public override void Send_FLPACKET_SERVER_SENDNNMESSAGE(uint client, uint message)
    {
        Messaging_Say(message, false);
    }

    public override void Send_FLPACKET_SERVER_LOADHINT(uint client, CostumeHint hint)
    {
        if (hint.type == HINT_COSTUME)
        {
            HUD_Comm_PreloadHead(hint.costume);
        }
    }

    public override void Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(uint client, uint sound)
    {
        ID_String id = new();
        id.id = sound;
        Sound_Play(SoundArch_Find(id), null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
    }

    public override void Send_FLPACKET_SERVER_SET_MUSIC(uint client, uint space_music, uint danger_music, uint battle_music, uint override_music, bool play_once, float cross_fade_duration)
    {
        StarSys_SetMusicOverride(space_music, danger_music, battle_music, override_music, cross_fade_duration, play_once);
    }

    public override void Send_FLPACKET_SERVER_CANCEL_MUSIC(uint client)
    {
        StarSys_ClearMusicOverride();
    }

    public override void Send_FLPACKET_COMMON_SET_VISITED_STATE(uint client, StdVector<VisitEntry> visits)
    {
        foreach (ref var visit in visits)
        {
            Player_SetVisitedState(visit.id, visit.flags, false);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_BEST_PATH(uint client, BestPath path)
    {
        bestPathFailed = path.failed;
        Player_ClearWaypoints();
        int count = path.waypoints.size();
        for (int i = 0; i < count; i++)
        {
            ref BestPathWaypoint waypoint = ref path.waypoints[i];
            uint @object = i == count - 1 ? Player_GetBestPathObject() : waypoint.@object;
            Player_AddWaypoint(waypoint.position, waypoint.system, @object);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(uint client, PlayerStats stats)
    {
        PlayerInfo_SetStats(stats);
    }

    public override void Send_FLPACKET_COMMON_POP_UP_DIALOG(uint client, FmtStr title, FmtStr text, uint buttons)
    {
        MissionMessage_ShowPopUp(title, text, buttons);
    }

    public override void Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(uint client, StdVector<GroupPosition> positions)
    {
        NavMap_SetGroupPositions(positions);
    }

    public override void Send_FLPACKET_COMMON_SET_MISSION_LOG(uint client, MissionLogData log)
    {
        StoryStar_SetMissionLog(log);
    }

    public override void Send_FLPACKET_COMMON_SET_INTERFACE_STATE(uint client, int state)
    {
        HUD_SetInterfaceState(state);
    }

    public override void Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(uint client, int level)
    {
        Player_SetRankLevel((uint)level);
    }

    public override void Send_FLPACKET_SERVER_SETGROUPFEELINGS(uint client, FLPACKET_SETGROUPFEELINGS info)
    {
        StdVector<Reputation.Relation> relations = new(info.relationCount);
        for (uint i = 0; i < info.relationCount; i++)
        {
            relations[(int)i].group = info.relations![i].group;
            relations[(int)i].feelings = info.relations[i].feeling;
        }
        Reputation.set(Text.Fit(info.name, 16 - 1), relations.data(), info.relationCount);
    }

    public override void Send_FLPACKET_SERVER_SCANNOTIFY(uint client, uint scanner, uint good)
    {
        if (Space_GetPlayer() != null)
        {
            MissionMessage_ScanNotify(scanner, good);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_4(uint client, uint player, uint group_id)
    {
        Chat_SetMemberValue(player, group_id);
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_3(uint client, uint player, uint rank)
    {
        Chat_SetMemberRank(player, rank);
        if (client == player)
        {
            Reputation.Vibe.SetRank(Player_GetReputation(), rank);
        }
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            StoryStar_SetNewRank(rank);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_5(uint client, uint player, uint system)
    {
        Chat_SetMemberSystem(player, system);
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_7(uint client, uint mission, uint set_by)
    {
        groupMissionOffer = mission;
        groupMissionLeader = set_by;
        if (groupMissionSequence != null)
        {
            groupMissionSequence.close_offer();
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE(uint client, string text)
    {
        Chat_SetMotd(text);
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_8(uint client, StdVector<uint> list)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }

        Player_ClearFormation();
        foreach (uint ship in list)
        {
            Player_AddFormationShip(ship);
        }
    }

    public override void Send_FLPACKET_SERVER_REPAIROBJECT(uint client, FLPACKET_REPAIROBJECT info)
    {
    }

    public override void Send_FLPACKET_SERVER_SET_STORY_CUE(uint client, uint cue)
    {
    }

    public override void Send_FLPACKET_SERVER_SETCARGO(uint client, EquipDescVector cargo)
    {
    }

    public override void Send_FLPACKET_SERVER_PLAYERLIST_2(uint client)
    {
    }

    public override void SendPacket(uint client, CDAPacket? packet)
    {
    }

    public override bool Startup(uint arg0, uint arg1)
    {
        return true;
    }

    public override void Shutdown()
    {
    }

    public override int DispatchMsgs()
    {
        return 1;
    }

    public override uint CDPClientProxy__GetSendQSize(uint client)
    {
        return 0;
    }

    public override uint CDPClientProxy__GetSendQBytes(uint client)
    {
        return 0;
    }

    public override double CDPClientProxy__GetLinkSaturation(uint client)
    {
        return 0.0;
    }

    public override void DumpPacketStats(string? file_name)
    {
    }
}

internal static partial class IClientS_cpp
{
    internal const int BEHAVIOR_EVENT_SWITCH_OUT = 3;

    public partial class SwitchOutEvent : ObjectGoneEvent
    {
    }

    internal const uint LOOT_JETTISONED = 1;
    internal const uint HINT_COSTUME = 1;

    public enum DirectiveKind
    {
        DIRECTIVE_CANCEL = 0,
        DIRECTIVE_DELAY = 1,
        DIRECTIVE_DOCK = 2,
        DIRECTIVE_FOLLOW = 3,
        DIRECTIVE_GOTO = 4,
        DIRECTIVE_IDLE = 5,
    }

    internal const int DIRECTIVE_INFO_NONE = 0;
    internal const int DIRECTIVE_INFO_BEHAVIOR = 1;
    internal const float LAUNCH_AIM_DISTANCE = 1e10f;

    internal static EquipDescVector EquipmentOf(CEqObjCreateInfo info)
    {
        EquipDescVector equipment = new();
        if (info.unknown6C != 0)
        {
            equipment.CopyFrom(Loadout.Get(info.unknown6C)!.equipment);
        }
        foreach (var item in info.equipment.equip)
        {
            equipment.equip.push_back(item.Clone());
        }
        return equipment;
    }

    internal static void ShowLaunch(uint owner, ushort launcher, in Vector position, in Vector direction)
    {
        if (owner == 0 || Space_IsPlayerShip(owner))
        {
            return;
        }

        GameObject? @object = ObjDB_FindByID(owner, (int)OBJDB_ANY);
        if (CEqObj.cast(@object) == null)
        {
            return;
        }

        CliLauncher? dropper = (CliLauncher?)((EquippedObj)@object!).get_client_equip(launcher);
        if (dropper != null && dropper.equip != null)
        {
            dropper.fired(direction * LAUNCH_AIM_DISTANCE + position);
        }
    }

    internal static void TellPlayerBehavior(int type, object? data)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }

        IBehaviorManager? behavior = CEqObj.cast(player)!.get_behavior_interface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.type = type;
            message.data = data;
            behavior.receive(message);
        }
    }
}
