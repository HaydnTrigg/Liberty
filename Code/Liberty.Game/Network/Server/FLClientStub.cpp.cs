
namespace Liberty.Game.Network;
using static Liberty.Game.Network.FLClientStub_cpp;

public partial class IClientImpl
{

    public override void Send_FLPACKET_COMMON_FIREWEAPON(uint client, XFireWeaponInfo info)
    {
        if (NewPacket<CDAPFireWeapon>(factory, FLPACKET_COMMON_FIREWEAPON) is CDAPFireWeapon packet)
        {
            packet.@object = info.@object;
            packet.target = new PacketVector(info.target.X, info.target.Y, info.target.Z);
            packet.hpIds.CopyFrom(info.hpIds);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATEEQUIP(uint client, XActivateEquip info)
    {
        if (NewPacket<CDAPActivateEquip>(factory, FLPACKET_COMMON_ACTIVATEEQUIP) is CDAPActivateEquip packet)
        {
            packet.ship = info.ship;
            packet.id = info.id;
            packet.activate = info.activate;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATECRUISE(uint client, XActivateCruise info)
    {
        if (NewPacket<CDAPActivateCruise>(factory, FLPACKET_COMMON_ACTIVATECRUISE) is CDAPActivateCruise packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            packet.unknown25 = info.unknown05;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(uint client, XActivateThrusters info)
    {
        if (NewPacket<CDAPActivateThrusters>(factory, FLPACKET_COMMON_ACTIVATETHRUSTERS) is CDAPActivateThrusters packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_SETTARGET(uint client, XSetTarget info)
    {
        if (NewPacket<CDAPSetTarget>(factory, FLPACKET_COMMON_SETTARGET) is CDAPSetTarget packet)
        {
            packet.ship = info.ship;
            packet.target = info.target;
            packet.slot = info.slot;
            packet.subObjID = info.subObjID;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_TRACTOROBJECTS(uint client, XTractorObjects info)
    {
        if (NewPacket<CDAPTractorObjects>(factory, FLPACKET_COMMON_TRACTOROBJECTS) is CDAPTractorObjects packet)
        {
            packet.ship = info.ship;
            packet.unknown24 = info.unknown04;
            packet.objects.CopyFrom(info.objects);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_GOTRADELANE(uint client, XGoTradelane info)
    {
        if (NewPacket<CDAPGoTradelane>(factory, FLPACKET_COMMON_GOTRADELANE) is CDAPGoTradelane packet)
        {
            packet.ship = info.ship;
            packet.ring1 = info.ring1;
            packet.ring2 = info.ring2;
            packet.instant = info.instant;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_STOPTRADELANE(uint client, uint ship, uint ring1, uint ring2)
    {
        if (NewPacket<CDAPStopTradelane>(factory, FLPACKET_COMMON_STOPTRADELANE) is CDAPStopTradelane packet)
        {
            packet.ship = ship;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_JETTISONCARGO(uint client, XJettisonCargo info)
    {
        if (NewPacket<CDAPJettisonCargo>(factory, FLPACKET_COMMON_JETTISONCARGO) is CDAPJettisonCargo packet)
        {
            packet.ship = info.ship;
            packet.slot = info.slot;
            packet.count = info.count;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_UPDATEOBJECT(uint client, SSPObjUpdateInfoSimple info)
    {
        if (NewPacket<CDAPUpdateObject>(factory, FLPACKET_COMMON_UPDATEOBJECT) is CDAPUpdateObject packet)
        {
            packet.data.dir = new PacketQuaternion(info.dir.W, info.dir.X, info.dir.Y, info.dir.Z);
            packet.data.pos = new PacketVector(info.pos.X, info.pos.Y, info.pos.Z);
            packet.data.timestamp = info.timestamp;
            packet.data.objID = info.objID;
            packet.data.state = info.state;
            packet.data.throttle = info.throttle;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_SET_WEAPON_GROUP(uint client, string groups)
    {
        if (NewPacket<CDAPSetWeaponGroup>(factory, FLPACKET_COMMON_SET_WEAPON_GROUP) is CDAPSetWeaponGroup packet)
        {
            packet.groups = groups;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_SET_VISITED_STATE(uint client, StdVector<VisitEntry> visits)
    {
        if (NewPacket<CDAPSetVisitedState>(factory, FLPACKET_COMMON_SET_VISITED_STATE) is CDAPSetVisitedState packet)
        {
            packet.visits.CopyFrom(visits);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_BEST_PATH(uint client, BestPath path)
    {
        if (NewPacket<CDAPRequestBestPath>(factory, FLPACKET_COMMON_REQUEST_BEST_PATH) is CDAPRequestBestPath packet)
        {
            packet.path.CopyFrom(path);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(uint client, PlayerStats stats)
    {
        if (NewPacket<CDAPRequestPlayerStats>(factory, FLPACKET_COMMON_REQUEST_PLAYER_STATS) is CDAPRequestPlayerStats packet)
        {
            packet.answer = true;
            packet.stats.CopyFrom(stats);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_POP_UP_DIALOG(uint client, FmtStr title, FmtStr text, uint buttons)
    {
        if (NewPacket<CDAPPopUpDialog>(factory, FLPACKET_COMMON_POP_UP_DIALOG) is CDAPPopUpDialog packet)
        {
            packet.title.CopyFrom(title);
            packet.text.CopyFrom(text);
            packet.button = buttons;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(uint client, StdVector<GroupPosition> positions)
    {
        if (NewPacket<CDAPRequestGroupPositions>(factory, FLPACKET_COMMON_REQUEST_GROUP_POSITIONS) is CDAPRequestGroupPositions packet)
        {
            packet.positions.CopyFrom(positions);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_SET_MISSION_LOG(uint client, MissionLogData log)
    {
        if (NewPacket<CDAPSetMissionLog>(factory, FLPACKET_COMMON_SET_MISSION_LOG) is CDAPSetMissionLog packet)
        {
            packet.log.CopyFrom(log);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_SET_INTERFACE_STATE(uint client, int state)
    {
        if (NewPacket<CDAPSetInterfaceState>(factory, FLPACKET_COMMON_SET_INTERFACE_STATE) is CDAPSetInterfaceState packet)
        {
            packet.state = state;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(uint client, int level)
    {
        if (NewPacket<CDAPRequestRankLevel>(factory, FLPACKET_COMMON_REQUEST_RANK_LEVEL) is CDAPRequestRankLevel packet)
        {
            packet.level = level;
            SendPacket(client, packet);
        }
    }

    public override void PlayerInitiateTrade(uint client, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x01;
            packet.unknown28 = target;
            SendPacket(client, packet);
        }
    }

    public override void PlayerTradeTarget(uint client, uint accepted)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x02;
            packet.unknown24 = accepted;
            SendPacket(client, packet);
        }
    }

    public override void PlayerAcceptTrade(uint client, uint target, bool accept)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x40;
            packet.unknown28 = target;
            packet.unknown30 = accept;
            SendPacket(client, packet);
        }
    }

    public override void PlayerSetTradeMoney(uint client, uint target, uint money)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x04;
            packet.unknown2C = money;
            packet.unknown28 = target;
            SendPacket(client, packet);
        }
    }

    public override void PlayerAddTradeEquip(uint client, uint target, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x08;
            packet.unknown34 = item.get_arch_id();
            packet.unknown38 = (uint)item.get_count();
            packet.unknown3C = item.status;
            packet.unknown28 = target;
            packet.unknown40 = item.get_id();
            SendPacket(client, packet);
        }
    }

    public override void PlayerRemoveTradeEquip(uint client, uint target, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x10;
            packet.unknown34 = item.get_arch_id();
            packet.unknown38 = (uint)item.get_count();
            packet.unknown28 = target;
            packet.unknown40 = item.get_id();
            SendPacket(client, packet);
        }
    }

    public override void PlayerRequestTrade(uint client, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x20;
            packet.unknown28 = target;
            SendPacket(client, packet);
        }
    }

    public override void PlayerStopTradeRequest(uint client, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = 0x80;
            packet.unknown28 = target;
            SendPacket(client, packet);
        }
    }

    public override void nullsub(uint arg0)
    {
    }

    public override void Send_FLPACKET_SERVER_LOGINRESPONSE(uint client, FLPACKET_LOGINRESPONSE info)
    {
        if (NewPacket<CDAPLoginResponse>(factory, FLPACKET_SERVER_LOGINRESPONSE) is CDAPLoginResponse packet)
        {
            packet.unknown20 = info.unknown00;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CHARACTERINFO(uint client, FLPACKET_CHARACTERINFO info)
    {
        CDAPCharacterInfo? packet = NewPacket<CDAPCharacterInfo>(factory, FLPACKET_SERVER_CHARACTERINFO);
        if (packet == null)
        {
            return;
        }

        StdList<CDAPCharacterInfo.Character> owned = new();
        StdList<CDAPCharacterInfo.Character?> characters = new();
        MetaNode<CCharacterSet.CharacterInfo>? node = null;

        while (info.characters.traverse(ref node, true))
        {
            CCharacterSet.CharacterInfo? from = node.data;
            if (from == null)
            {
                continue;
            }

            CDAPCharacterInfo.Character to = new CDAPCharacterInfo.Character();
            owned.push_back(to);

            to.id = from.id;
            to.unknown200 = from.unknown200 ? (byte)1 : (byte)0;
            to.unknown201 = from.unknown201 ? (byte)1 : (byte)0;
            to.inUse = from.inUse ? (byte)1 : (byte)0;
            to.name = from.name;
            to.description = from.description;
            to.unknown224 = from.unknown224;
            to.unknown228 = from.unknown228;
            to.unknown22C = from.unknown22C;
            to.unknown230 = from.unknown230;
            to.unknown234 = from.unknown234;
            to.unknown238 = from.unknown260;
            to.unknown23C = from.unknown264;
            to.unknown240 = from.unknown268;
            to.unknown244 = from.unknown26C;
            to.unknown248 = from.unknown270;
            to.unknown250 = from.unknown244;
            to.unknown254 = from.unknown238;
            to.unknown258 = from.unknown240;
            to.unknown25C = from.unknown23C;

            to.costume = new PacketCostume();
            to.costume.CopyFrom(from.costume);
            to.commCostume = new PacketCostume();
            to.commCostume.CopyFrom(from.commCostume);

            foreach (EquipDesc desc in from.equipment.equip)
            {
                PacketEquipItem? item = NewPacketEquipItem(desc);

                item.unknown0F = desc.get_temporary();
                if (item.hardpoint == null)
                {
                    SetHardpoint(item, desc.get_hardpoint().value);
                }
                to.equipment.Add(item);
            }

            to.collisionGroups.CopyFrom(from.collisionGroups);
            characters.push_back(to);
        }

        packet.SetCharacters(characters);
        packet.unknown20 = info.unknown14;
        SendPacket(client, packet);

        foreach (CDAPCharacterInfo.Character character in owned)
        {
            character.Delete();
        }
    }

    public override void Send_FLPACKET_SERVER_CHARSELECTVERIFIED(uint client, FLPACKET_CHARSELECTVERIFIED info)
    {
        if (NewPacket<CDAPCharSelectVerified>(factory, FLPACKET_SERVER_CHARSELECTVERIFIED) is CDAPCharSelectVerified packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown28 = info.unknown08;
            packet.accepted = info.accepted;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETSTARTROOM(uint client, uint @base, uint room)
    {
        if (NewPacket<CDAPSetStartRoom>(factory, FLPACKET_SERVER_SETSTARTROOM) is CDAPSetStartRoom packet)
        {
            packet.unknown20 = @base;
            packet.unknown24 = room;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYCHARACTER(uint client, uint room, uint id)
    {
        if (NewPacket<CDAPGFDestroyCharacter>(factory, FLPACKET_SERVER_GFDESTROYCHARACTER) is CDAPGFDestroyCharacter packet)
        {
            packet.unknown20 = room;
            packet.unknown24 = id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFUPDATECHAR(uint client, CharacterProperties character)
    {
        if (NewPacket<CDAPGFUpdateChar>(factory, FLPACKET_SERVER_GFUPDATECHAR) is CDAPGFUpdateChar packet)
        {
            packet.character.CopyFrom(character);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(uint client, uint room)
    {
        if (NewPacket<CDAPGFCompleteCharList>(factory, FLPACKET_SERVER_GFCOMPLETECHARLIST) is CDAPGFCompleteCharList packet)
        {
            packet.unknown20 = room;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(uint client, ScriptBehavior behavior)
    {
        if (NewPacket<CDAPGFScriptBehavior>(factory, FLPACKET_SERVER_GFSCRIPTBEHAVIOR) is CDAPGFScriptBehavior packet)
        {
            packet.behavior.CopyFrom(behavior);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(uint client, uint room, uint id)
    {
        if (NewPacket<CDAPGFDestroyScriptBehavior>(factory, FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR) is CDAPGFDestroyScriptBehavior packet)
        {
            packet.unknown20 = room;
            packet.unknown24 = id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(uint client, uint room)
    {
        if (NewPacket<CDAPGFCompleteScriptBehaviorList>(factory, FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST) is CDAPGFCompleteScriptBehaviorList packet)
        {
            packet.unknown20 = room;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(uint client, AmbientScriptProperties script)
    {
        if (NewPacket<CDAPGFUpdateAmbientScript>(factory, FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT) is CDAPGFUpdateAmbientScript packet)
        {
            packet.script.CopyFrom(script);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(uint client, uint room, uint id)
    {
        if (NewPacket<CDAPGFDestroyAmbientScript>(factory, FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT) is CDAPGFDestroyAmbientScript packet)
        {
            packet.unknown20 = room;
            packet.unknown24 = id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(uint client, uint room)
    {
        if (NewPacket<CDAPGFCompleteAmbientScriptList>(factory, FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST) is CDAPGFCompleteAmbientScriptList packet)
        {
            packet.unknown20 = room;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(uint client, uint @base, uint id)
    {
        if (NewPacket<CDAPGFDestroyMissionComputer>(factory, FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER) is CDAPGFDestroyMissionComputer packet)
        {
            packet.unknown20 = @base;
            packet.unknown24 = id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(uint client, MissionVendorProperties mission)
    {
        if (NewPacket<CDAPGFUpdateMissionComputer>(factory, FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER) is CDAPGFUpdateMissionComputer packet)
        {
            packet.mission.CopyFrom(mission);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(uint client, uint @base)
    {
        if (NewPacket<CDAPGFCompleteMissionComputerList>(factory, FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST) is CDAPGFCompleteMissionComputerList packet)
        {
            packet.unknown20 = @base;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(uint client, MissionVendorAcceptance acceptance)
    {
        if (NewPacket<CDAPGFMissionVendorAcceptance>(factory, FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE) is CDAPGFMissionVendorAcceptance packet)
        {
            packet.acceptance.CopyFrom(acceptance);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(uint client, uint reason)
    {
        if (NewPacket<CDAPGFMissionVendorWhyEmpty>(factory, FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY) is CDAPGFMissionVendorWhyEmpty packet)
        {
            packet.unknown20 = (byte)reason;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(uint client, uint @base, uint id)
    {
        if (NewPacket<CDAPGFDestroyNewsBroadcast>(factory, FLPACKET_SERVER_GFDESTROYNEWSBROADCAST) is CDAPGFDestroyNewsBroadcast packet)
        {
            packet.unknown20 = @base;
            packet.unknown24 = id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(uint client, NewsBroadcastProperties news)
    {
        if (NewPacket<CDAPGFUpdateNewsBroadcast>(factory, FLPACKET_SERVER_GFUPDATENEWSBROADCAST) is CDAPGFUpdateNewsBroadcast packet)
        {
            packet.news.CopyFrom(news);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(uint client, uint @base)
    {
        if (NewPacket<CDAPGFCompleteNewsBroadcastList>(factory, FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST) is CDAPGFCompleteNewsBroadcastList packet)
        {
            packet.unknown20 = @base;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CREATESOLAR(uint client, CSolarCreateInfo info)
    {
        CDAPCreateSolar? packet = NewPacket<CDAPCreateSolar>(factory, FLPACKET_SERVER_CREATESOLAR);
        if (packet == null)
        {
            return;
        }

        SetCreateObject(packet, info);
        packet.unknown9C = info.destructible;
        packet.unknown9D = info.flagged;

        if (!SinglePlayer())
        {
            Reputation.Vibe.GetAffiliation(packet.rep, ref packet.affiliation, false);
            Reputation.Vibe.AttitudeTowards(packet.rep, info.unknownB0, ref packet.attitude);

            string? name = null;
            Reputation.Vibe.GetName(packet.rep, packet.firstName, packet.secondName, ref name);
        }

        SendPacket(client, packet);
    }

    public override void Send_FLPACKET_SERVER_CREATESHIP(uint client, CShipCreateInfo info)
    {
        CDAPCreateShip? packet = NewPacket<CDAPCreateShip>(factory, FLPACKET_SERVER_CREATESHIP);
        if (packet == null)
        {
            return;
        }

        SetCreateObject(packet, info);
        packet.unknown9C = info.usingTradelane;
        packet.unknownBC = info.ownerPlayer;
        packet.unknownC0 = (ushort)info.groupName;
        packet.unknownC2 = (byte)info.rank;
        packet.unknownB8 = info.throttle;
        packet.unknownA0 = new PacketVector(info.velocity.X, info.velocity.Y, info.velocity.Z);
        packet.unknownAC = new PacketVector(info.angularVelocity.X, info.angularVelocity.Y, info.angularVelocity.Z);
        packet.unknownE8 = info.flagged;
        packet.unknownC4 = (ushort)info.groupID;

        if (!SinglePlayer())
        {
            FmtStr firstName = new FmtStr();
            FmtStr secondName = new FmtStr();
            string? name = null;

            Reputation.Vibe.GetName(packet.rep, firstName, secondName, ref name);
            if (name != null && CRuntime.CharAt(name, 0) != 0)
            {
                packet.SetName(name);
            }
            else
            {
                packet.firstName.CopyFrom(firstName);
                packet.secondName.CopyFrom(secondName);
            }

            Reputation.Vibe.GetAffiliation(packet.rep, ref packet.affiliation, false);
            Reputation.Vibe.AttitudeTowards(packet.rep, info.playerVibe, ref packet.attitude);
        }

        SendPacket(client, packet);
    }

    public override void Send_FLPACKET_SERVER_CREATELOOT(uint client, FLPACKET_CREATELOOT info)
    {
        CDAPCreateLoot? packet = NewPacket<CDAPCreateLoot>(factory, FLPACKET_SERVER_CREATELOOT);
        if (packet == null)
        {
            return;
        }

        packet.unknown20 = info.ownerID;
        packet.unknown24 = (byte)info.unknown04;

        for (uint i = 0; i < info.count; i++)
        {
            FLPACKET_CREATELOOT_ITEM from = info.items[i];
            CDAPCreateLoot.Item item = new CDAPCreateLoot.Item();

            item.unknown00 = from.id;
            item.unknown04 = from.contentsArchID;
            item.unknown08 = from.contentsHitPts;
            item.unknown0C = (ushort)from.units;
            item.unknown10 = from.archID;
            item.unknown14 = from.hitPts;
            item.unknown18 = from.name;
            item.unknown1C = new PacketVector(from.position.X, from.position.Y, from.position.Z);
            item.unknown28 = new PacketVector(from.velocity.X, from.velocity.Y, from.velocity.Z);
            item.unknown34 = new PacketQuaternion(from.orientation.W, from.orientation.Y, from.orientation.X, from.orientation.Z);
            item.unknown44 = from.flagged;
            item.unknown45 = from.temporary;
            packet.AddItem(item);
        }

        SendPacket(client, packet);
    }

    public override void Send_FLPACKET_SERVER_CREATEMINE(uint client, FLPACKET_CREATEMINE info)
    {
        if (NewPacket<CDAPCreateMine>(factory, FLPACKET_SERVER_CREATEMINE) is CDAPCreateMine packet)
        {
            packet.unknown20 = info.id;
            packet.unknown24 = info.archID;
            packet.unknown28 = info.ownerID;
            packet.unknown2C = info.launcherID;
            packet.unknown40 = new PacketVector(info.position.X, info.position.Y, info.position.Z);
            packet.unknown30 = new PacketQuaternion(info.orientation.W, info.orientation.X, info.orientation.Y, info.orientation.Z);
            packet.unknown4C = new PacketVector(info.velocity.X, info.velocity.Y, info.velocity.Z);
            packet.unknown58 = new PacketVector(info.angularVelocity.X, info.angularVelocity.Y, info.angularVelocity.Z);
            packet.unknown64 = info.unknown44;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CREATEGUIDED(uint client, FLPACKET_CREATEGUIDED info)
    {
        if (NewPacket<CDAPCreateGuided>(factory, FLPACKET_SERVER_CREATEGUIDED) is CDAPCreateGuided packet)
        {
            packet.unknown20 = info.unknown2C;
            packet.unknown24 = info.archID;
            packet.unknown28 = info.ownerID;
            packet.unknown2C = info.launcherID;
            packet.unknown30 = info.targetID;
            packet.unknown34 = info.targetSubObj;
            packet.unknown38 = info.id;
            packet.unknown3C = new PacketVector(info.position.X, info.position.Y, info.position.Z);
            packet.unknown48 = new PacketQuaternion(info.orientation.W, info.orientation.X, info.orientation.Y, info.orientation.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CREATECOUNTER(uint client, FLPACKET_CREATEMINE info)
    {
        if (NewPacket<CDAPCreateCounter>(factory, FLPACKET_SERVER_CREATECOUNTER) is CDAPCreateCounter packet)
        {
            packet.unknown20 = info.archID;
            packet.unknown24 = info.id;
            packet.unknown28 = info.unknown44;
            packet.unknown2C = info.ownerID;
            packet.unknown30 = info.launcherID;
            packet.unknown44 = new PacketVector(info.position.X, info.position.Y, info.position.Z);
            packet.unknown34 = new PacketQuaternion(info.orientation.W, info.orientation.X, info.orientation.Y, info.orientation.Z);
            packet.unknown50 = new PacketVector(info.velocity.X, info.velocity.Y, info.velocity.Z);
            packet.unknown5C = new PacketVector(info.angularVelocity.X, info.angularVelocity.Y, info.angularVelocity.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(uint client, FLPACKET_EXPLODEASTEROIDMINE info)
    {
        if (NewPacket<CDAPExplodeAsteroidMine>(factory, FLPACKET_SERVER_EXPLODEASTEROIDMINE) is CDAPExplodeAsteroidMine packet)
        {
            packet.unknown20 = info.id;
            packet.unknown24 = new PacketVector(info.position.X, info.position.Y, info.position.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETGUIDEDTARGET(uint client, uint arg1, uint arg2, ushort arg3)
    {
        if (NewPacket<CDAPSetGuidedTarget>(factory, FLPACKET_SERVER_SETGUIDEDTARGET) is CDAPSetGuidedTarget packet)
        {
            packet.unknown20 = arg1;
            packet.unknown24 = arg2;
            packet.unknown28 = arg3;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_DESTROYOBJECT(uint client, FLPACKET_DESTROYOBJECT info)
    {
        if (NewPacket<CDAPDestroyObject>(factory, FLPACKET_SERVER_DESTROYOBJECT) is CDAPDestroyObject packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = (byte)info.unknown04;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_ACTIVATEOBJECT(uint client, FLPACKET_ACTIVATEOBJECT info)
    {
        if (NewPacket<CDAPActivateObject>(factory, FLPACKET_SERVER_ACTIVATEOBJECT) is CDAPActivateObject packet)
        {
            packet.unknown20 = info.id;
            packet.unknown28 = info.index;
            packet.unknown24 = info.active ? (byte)1 : (byte)0;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_DAMAGEOBJECT(uint client, uint @object, DamageList damage)
    {
        if (NewPacket<CDAPDamageSpaceObj>(factory, FLPACKET_SERVER_DAMAGEOBJECT) is CDAPDamageSpaceObj packet)
        {
            packet.unknown20 = @object;
            packet.SetDamage(damage);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_ITEMTRACTORED(uint client, FLPACKET_ITEMTRACTORED info)
    {
        if (NewPacket<CDAPItemTractored>(factory, FLPACKET_SERVER_ITEMTRACTORED) is CDAPItemTractored packet)
        {
            packet.unknown20 = info.loot;
            packet.unknown24 = info.ship;
            packet.unknown28 = info.tractor;
            packet.unknown2A = info.count;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_USE_ITEM(uint client, FLPACKET_USEITEM info)
    {
        if (NewPacket<CDAPUseItem>(factory, FLPACKET_SERVER_USE_ITEM) is CDAPUseItem packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown26 = info.unknown06;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETHULLSTATUS(uint client, float status)
    {
        if (NewPacket<CDAPSetHullStatus>(factory, FLPACKET_SERVER_SETHULLSTATUS) is CDAPSetHullStatus packet)
        {
            packet.unknown20 = status;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(uint client, StdList<CollisionGroupDesc> groups)
    {
        if (NewPacket<CDAPSetCollisionGroups>(factory, FLPACKET_SERVER_SETCOLLISIONGROUPS) is CDAPSetCollisionGroups packet)
        {
            packet.SetGroups(groups);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_BURNFUSE(uint client, FLPACKET_BURNFUSE info)
    {
        if (NewPacket<CDAPBurnFuse>(factory, FLPACKET_SERVER_BURNFUSE) is CDAPBurnFuse packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            packet.unknown2C = info.unknown0C;
            packet.unknown30 = info.unknown10;
            packet.unknown34 = info.unknown14;
            packet.unknown38 = info.unknown18;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_FORMATION_UPDATE(uint client, uint ship, ref Vector offset)
    {
        if (NewPacket<CDAPFormationUpdate>(factory, FLPACKET_SERVER_FORMATION_UPDATE) is CDAPFormationUpdate packet)
        {
            packet.unknown20 = ship;
            packet.unknown24 = new PacketVector(offset.X, offset.Y, offset.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETDIRECTIVE(uint client, ref FLPACKET_SETDIRECTIVE info)
    {
        if (NewPacket<CDAPSetDirective>(factory, FLPACKET_SERVER_SETDIRECTIVE) is CDAPSetDirective packet)
        {
            packet.directive = info;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MARKOBJ(uint client, uint @object, uint mark)
    {
        if (NewPacket<CDAPMarkObj>(factory, FLPACKET_SERVER_MARKOBJ) is CDAPMarkObj packet)
        {
            packet.unknown20 = @object;
            packet.unknown24 = (byte)mark;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REPAIROBJECT(uint client, FLPACKET_REPAIROBJECT info)
    {
        if (NewPacket<CDAPRepairObject>(factory, FLPACKET_SERVER_REPAIROBJECT) is CDAPRepairObject packet)
        {
            packet.unknown24 = info.unknown04;
            packet.unknown20 = info.unknown00;
            packet.unknown28 = info.unknown08;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(uint client, uint ship_id, EquipDescVector cargo, byte arg3)
    {
        if (NewPacket<CDAPRemoteObjectCargoUpdate>(factory, FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE) is CDAPRemoteObjectCargoUpdate packet)
        {
            packet.unknown24 = arg3;
            packet.unknown28 = ship_id;
            AddEquipment(packet.equipment, cargo, false);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(uint client, uint @object, EquipDesc item)
    {
        if (NewPacket<CDAPObjectCargoUpdate>(factory, FLPACKET_SERVER_OBJECTCARGOUPDATE) is CDAPObjectCargoUpdate packet)
        {
            packet.unknown20 = @object;
            packet.unknown28 = item.get_id();
            packet.unknown24 = item.get_arch_id();
            packet.unknown2A = (ushort)item.get_count();
            packet.unknown2C = item.status;
            packet.unknown30 = item.get_temporary() ? (byte)1 : (byte)0;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SCANNOTIFY(uint client, uint scanner, uint good)
    {
        if (NewPacket<CDAPScanNotify>(factory, FLPACKET_SERVER_SCANNOTIFY) is CDAPScanNotify packet)
        {
            packet.unknown20 = scanner;
            packet.unknown24 = good;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(uint client, FLPACKET_SYSTEM_SWITCH_OUT info)
    {
        if (NewPacket<CDAPSystemSwitchOut>(factory, FLPACKET_SERVER_SYSTEM_SWITCH_OUT) is CDAPSystemSwitchOut packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(uint client, FLPACKET_SYSTEM_SWITCH_IN info)
    {
        if (NewPacket<CDAPSystemSwitchIn>(factory, FLPACKET_SERVER_SYSTEM_SWITCH_IN) is CDAPSystemSwitchIn packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = new PacketVector(info.unknown08.X, info.unknown08.Y, info.unknown08.Z);
            packet.unknown34 = new PacketQuaternion(info.unknown14.W, info.unknown14.X, info.unknown14.Y, info.unknown14.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_LAND(uint client, FLPACKET_LAND info)
    {
        if (NewPacket<CDAPLand>(factory, FLPACKET_SERVER_LAND) is CDAPLand packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown28 = info.unknown08;
            packet.unknown24 = info.unknown04;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_LAUNCH(uint client, FLPACKET_LAUNCH info)
    {
        if (NewPacket<CDAPLaunch>(factory, FLPACKET_SERVER_LAUNCH) is CDAPLaunch packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            packet.unknown2C = new PacketVector(info.unknown1C.X, info.unknown1C.Y, info.unknown1C.Z);
            packet.unknown38 = new PacketQuaternion(info.unknown0C.W, info.unknown0C.X, info.unknown0C.Y, info.unknown0C.Z);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(uint client, bool response, uint ship)
    {
        if (NewPacket<CDAPRequestCreateShipResp>(factory, FLPACKET_SERVER_REQUESTCREATESHIPRESP) is CDAPRequestCreateShipResp packet)
        {
            packet.unknown24 = ship;
            packet.unknown20 = response;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETSHIPARCH(uint client, uint arch_id)
    {
        if (NewPacket<CDAPSetShipArch>(factory, FLPACKET_SERVER_SETSHIPARCH) is CDAPSetShipArch packet)
        {
            packet.unknown20 = arch_id;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETEQUIPMENT(uint client, EquipDescVector equipment)
    {
        if (NewPacket<CDAPSetEquipment>(factory, FLPACKET_SERVER_SETEQUIPMENT) is CDAPSetEquipment packet)
        {
            AddEquipment(packet.equipment, equipment, true);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETCARGO(uint client, EquipDescVector cargo)
    {
        if (NewPacket<CDAPSetCargo>(factory, FLPACKET_SERVER_SETCARGO) is CDAPSetCargo packet)
        {
            AddEquipment(packet.equipment, cargo, true);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETADDITEM(uint client, uint combined, EquipDesc item)
    {
        if (NewPacket<CDAPSetAddItem>(factory, FLPACKET_SERVER_SETADDITEM) is CDAPSetAddItem packet)
        {
            packet.unknown20 = item.get_arch_id();
            packet.unknown30 = item.get_id();
            packet.unknown34 = item.status;
            packet.unknown24 = (uint)item.get_count();
            packet.unknown38 = item.is_equipped();
            packet.unknown39 = item.get_temporary();
            packet.unknown2C = combined;
            if (!item.is_internal())
            {
                string hardpoint = item.get_hardpoint().value;
                packet.SetHardpoint(hardpoint, (uint)hardpoint.Length);
            }
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETREMOVEITEM(uint client, uint result, ushort id, uint count)
    {
        if (NewPacket<CDAPSetRemoveItem>(factory, FLPACKET_SERVER_SETREMOVEITEM) is CDAPSetRemoveItem packet)
        {
            packet.unknown28 = result;
            packet.unknown20 = id;
            packet.unknown24 = count;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETCASH(uint client, uint cash)
    {
        if (NewPacket<CDAPSetCash>(factory, FLPACKET_SERVER_SETCASH) is CDAPSetCash packet)
        {
            packet.unknown20 = cash;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETREPUTATION(uint client, FLPACKET_SETREPUTATION info)
    {
        if (NewPacket<CDAPSetReputation>(factory, FLPACKET_SERVER_SETREPUTATION) is CDAPSetReputation packet)
        {
            packet.target = (uint)info.vibe;
            packet.affiliation = info.affiliation;
            packet.firstName.CopyFrom(info.firstName);
            packet.secondName.CopyFrom(info.secondName);
            string name = Text.FromWide(info.name);
            packet.SetName(name, (uint)name.Length);
            AddRelations(packet.relations, info.relations, info.relationCount);
            packet.unknown30 = info.attitude;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_ADJUSTATTITUDE(uint client, FLPACKET_ADJUSTATTITUDE info)
    {
        if (NewPacket<CDAPAdjustAttitude>(factory, FLPACKET_SERVER_ADJUSTATTITUDE) is CDAPAdjustAttitude packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETGROUPFEELINGS(uint client, FLPACKET_SETGROUPFEELINGS info)
    {
        if (NewPacket<CDAPSetGroupFeelings>(factory, FLPACKET_SERVER_SETGROUPFEELINGS) is CDAPSetGroupFeelings packet)
        {
            packet.SetName(info.name, (uint)(info.name.Length + 1));
            AddRelations(packet.relations, info.relations, info.relationCount);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(uint client, FLPACKET_REQUESTSPACESCRIPT info)
    {
        if (NewPacket<CDAPRequestSpaceScript>(factory, FLPACKET_SERVER_REQUESTSPACESCRIPT) is CDAPRequestSpaceScript packet)
        {
            packet.unknown20 = info.unknown000;
            packet.unknown28 = info.unknown108;
            if (info.unknown114 == 1)
            {
                packet.unknown34 = true;
            }
            else if (info.unknown114 == 2)
            {
                packet.unknown34 = false;
            }
            packet.SetScript(info.script, (uint)global::System.Math.Min(info.script.Length, 260 - 1));
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SENDCOMM(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int line_count, uint type, float radio_silence, bool global)
    {
        if (NewPacket<CDAPSendComm>(factory, FLPACKET_SERVER_SENDCOMM) is CDAPSendComm packet)
        {
            packet.unknown20 = sender;
            packet.unknown24 = receiver;
            packet.unknown28 = voice;
            packet.costume = costume;
            packet.unknown60 = name;
            packet.SetLines(lines, line_count);
            packet.unknown6C = type;
            packet.unknown70 = radio_silence;
            packet.unknown74 = @global;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SENDNNMESSAGE(uint client, uint message)
    {
        if (NewPacket<CDAPSendNNMessage>(factory, FLPACKET_SERVER_SENDNNMESSAGE) is CDAPSendNNMessage packet)
        {
            packet.unknown20 = message;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(uint client, FLPACKET_SETMISSIONMESSAGE info)
    {
        if (NewPacket<CDAPSetMissionMessage>(factory, FLPACKET_SERVER_SET_MISSION_MESSAGE) is CDAPSetMissionMessage packet)
        {
            packet.text.CopyFrom(info.text);
            packet.unknown28 = info.unknown18;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(uint client, FLPACKET_REPLACEMISSIONOBJECTIVE info)
    {
        if (NewPacket<CDAPReplaceMissionObjective>(factory, FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE) is CDAPReplaceMissionObjective packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown20;
            packet.text.CopyFrom(info.text);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(uint client, FLPACKET_SETMISSIONOBJECTIVES info)
    {
        CDAPSetMissionObjectives? packet = NewPacket<CDAPSetMissionObjectives>(factory, FLPACKET_SERVER_SETMISSIONOBJECTIVES);
        if (packet == null)
        {
            return;
        }

        packet.unknown20 = info.unknown00;
        packet.unknown24 = info.unknown3C;
        packet.unknown28.CopyFrom(info.unknown0C);
        packet.unknown30.CopyFrom(info.unknown24);

        for (uint i = 0; i < info.objectiveCount; i++)
        {
            CDAPSetMissionObjectives.Objective objective = new CDAPSetMissionObjectives.Objective();

            objective.unknown00 = (byte)info.objectives[i].unknown18;
            objective.text.CopyFrom(info.objectives[i].text);
            packet.AddObjective(objective);
        }

        SendPacket(client, packet);
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(uint client, FLPACKET_SETMISSIONOBJECTIVESTATE info)
    {
        if (NewPacket<CDAPSetMissionObjectiveState>(factory, FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE) is CDAPSetMissionObjectiveState packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = (ushort)info.unknown08;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISSIONSAVEA(uint client, uint strid)
    {
        if (NewPacket<CDAPMissionSaveA>(factory, FLPACKET_SERVER_MISSIONSAVEA) is CDAPMissionSaveA packet)
        {
            packet.unknown20 = strid;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(uint client, FLPACKET_CFGINTERFACENOTIFICATION info)
    {
        if (NewPacket<CDAPCfgInterfaceNotification>(factory, FLPACKET_SERVER_CFGINTERFACENOTIFICATION) is CDAPCfgInterfaceNotification packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETNUMKILLS(uint client, uint kills)
    {
        if (NewPacket<CDAPSetNumKills>(factory, FLPACKET_SERVER_SETNUMKILLS) is CDAPSetNumKills packet)
        {
            packet.unknown20 = kills;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(uint client, uint successes)
    {
        if (NewPacket<CDAPSetMissionSuccesses>(factory, FLPACKET_SERVER_SETMISSIONSUCCESSES) is CDAPSetMissionSuccesses packet)
        {
            packet.unknown20 = successes;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONFAILURES(uint client, uint failures)
    {
        if (NewPacket<CDAPSetMissionFailures>(factory, FLPACKET_SERVER_SETMISSIONFAILURES) is CDAPSetMissionFailures packet)
        {
            packet.unknown20 = failures;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_LOADHINT(uint client, CostumeHint hint)
    {
        if (NewPacket<CDAPLoadHint>(factory, FLPACKET_SERVER_LOADHINT) is CDAPLoadHint packet)
        {
            packet.hint.CopyFrom(hint);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REQUEST_RETURNED(uint client, uint ship, uint type, int response, int param)
    {
        if (NewPacket<CDAPRequestReturned>(factory, FLPACKET_SERVER_REQUEST_RETURNED) is CDAPRequestReturned packet)
        {
            packet.unknown20 = ship;
            packet.unknown24 = (byte)type;
            packet.unknown25 = (sbyte)response;
            packet.unknown26 = (sbyte)param;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SET_CAMERA(uint client, FLPACKET_SETCAMERA info)
    {
        if (NewPacket<CDAPSetCamera>(factory, FLPACKET_SERVER_SET_CAMERA) is CDAPSetCamera packet)
        {
            packet.unknown20 = new PacketVector(info.unknown00.X, info.unknown00.Y, info.unknown00.Z);
            packet.unknown2C = new PacketQuaternion(info.unknown0C.W, info.unknown0C.X, info.unknown0C.Y, info.unknown0C.Z);
            packet.unknown3C = info.unknown1C;
            packet.unknown40 = info.unknown20;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_REVERT_CAMERA(uint client)
    {
        if (NewPacket<CDAPRevertCamera>(factory, FLPACKET_SERVER_REVERT_CAMERA) is CDAPRevertCamera packet)
        {
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SET_STORY_CUE(uint client, uint cue)
    {
        if (NewPacket<CDAPSetStoryCue>(factory, FLPACKET_SERVER_SET_STORY_CUE) is CDAPSetStoryCue packet)
        {
            packet.unknown20 = cue;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_SET_MUSIC(uint client, uint space_music, uint danger_music, uint battle_music, uint override_music, bool play_once, float cross_fade_duration)
    {
        if (NewPacket<CDAPSetMusic>(factory, FLPACKET_SERVER_SET_MUSIC) is CDAPSetMusic packet)
        {
            packet.unknown20 = space_music;
            packet.unknown24 = danger_music;
            packet.unknown28 = battle_music;
            packet.unknown2C = override_music;
            packet.unknown30 = play_once;
            packet.unknown34 = cross_fade_duration;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_CANCEL_MUSIC(uint client)
    {
        if (NewPacket<CDAPCancelMusic>(factory, FLPACKET_SERVER_CANCEL_MUSIC) is CDAPCancelMusic packet)
        {
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(uint client, uint sound)
    {
        if (NewPacket<CDAPPlaySoundEffect>(factory, FLPACKET_SERVER_PLAY_SOUND_EFFECT) is CDAPPlaySoundEffect packet)
        {
            packet.unknown20 = sound;
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_PLAYERLIST(uint client, string? name, uint player, sbyte quiet)
    {
        if (NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST) is CDAPPlayerList packet)
        {
            packet.unknown20 = 1;
            packet.unknown2C = (byte)quiet;
            packet.SetName(name, player);
            SendPacket(client, packet);
        }
    }

    public override void PlayerIsLeavingServer(uint client, uint player)
    {
        if (NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST) is CDAPPlayerList packet)
        {
            packet.unknown20 = 2;
            packet.SetName(null, player);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_PLAYERLIST_2(uint client)
    {
        if (NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST) is CDAPPlayerList packet)
        {
            packet.unknown20 = 0;
            packet.SetName(null, 0);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_6(uint client, uint ship_id, uint group_id)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown28(ship_id);
            packet.SetUnknown34(group_id);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_7(uint client, uint mission, uint set_by)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown38(mission, set_by);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE(uint client, string text)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown40(text);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_2(uint client, uint ship_id, uint affiliation)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown28(ship_id);
            packet.SetUnknown54(affiliation);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_3(uint client, uint player, uint rank)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown24(player);
            packet.SetUnknown2C((ushort)rank);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_4(uint client, uint player, uint group_id)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown24(player);
            packet.SetUnknown34(group_id);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_5(uint client, uint player, uint system)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            packet.SetUnknown24(player);
            packet.SetUnknown30(system);
            SendPacket(client, packet);
        }
    }

    public override void Send_FLPACKET_SERVER_MISCOBJUPDATE_8(uint client, StdVector<uint> list)
    {
        if (NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE) is CDAPMiscObjUpdate packet)
        {
            foreach (uint value in list)
            {
                packet.AddUnknown5C(value);
            }
            SendPacket(client, packet);
        }
    }

    public virtual void DispatchChat(CHAT_ID to, CHAT_ID from, uint size, object? rdl)
    {
        if (NewPacket<CDAPChatMsg>(factory, FLPACKET_COMMON_CHATMSG) is CDAPChatMsg packet)
        {
            packet.SetData((byte[]?)rdl, size);
            packet.to = to;
            packet.from = from;
            SendPacket(to.id, packet);
        }
    }

    public override void DumpPacketStats(string? file_name)
    {
        GetPacketFactory().DumpStats(file_name);
    }
}

internal static partial class FLClientStub_cpp
{
    internal static void AddEquipment(PacketEquipList list, EquipDescVector equipment, bool mounted)
    {
        foreach (EquipDesc desc in equipment.equip)
        {
            if (mounted || !desc.is_equipped())
            {
                list.Add(NewPacketEquipItem(desc));
            }
        }
    }

    internal static void SetCreateObject(CDAPCreateObjectPacket? packet, CEqObjCreateInfo info)
    {
        packet.id = info.id;
        packet.archID = info.archID;
        packet.unknown28 = info.@base;
        packet.rep = info.vibe;
        packet.voiceID = info.voiceID;
        packet.hitPoints = info.hitPts;
        packet.unknown6C = info.unknown6C;
        packet.costume.CopyFrom(info.costume);
        packet.pos = new PacketVector(info.pos.X, info.pos.Y, info.pos.Z);
        packet.dir = new PacketQuaternion(info.orientation.W, info.orientation.X, info.orientation.Y, info.orientation.Z);
        AddEquipment(packet.equipment, info.equipment, true);
        packet.groups.CopyFrom(info.collisionGroups);
        packet.damage.CopyFrom(info.damage);
    }

    internal static void AddRelations(StdList<FLPACKET_REPRELATION> list, FLPACKET_REPRELATION[]? relations, uint count)
    {
        for (uint i = 0; i < count; i++)
        {
            list.push_back(relations[i]);
        }
    }
}
