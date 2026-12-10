
namespace Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.FLClientPacketHandler_cpp;
using static Liberty.Game.Network.Client.Globals;

public partial class IServerImpl
{
    private static FLPACKET_LOGINRESPONSE HandlePacket_info = new();

    private static CShipCreateInfo HandlePacket_info2 = new();

    private static CSolarCreateInfo HandlePacket_info3 = new();

    private static FLPACKET_DESTROYOBJECT HandlePacket_info4 = new();

    private static FLPACKET_ACTIVATEOBJECT HandlePacket_info5 = new();

    private static FLPACKET_SYSTEM_SWITCH_OUT HandlePacket_info6 = new();

    private static FLPACKET_SYSTEM_SWITCH_IN HandlePacket_info7 = new();

    public void HandlePacket(CDAPacket? packet)
    {
        switch (packet!.type)
        {

            case FLPACKET_COMMON_UPDATEOBJECT:
                {
                    ref UpdateObjectData data = ref ((CDAPUpdateObject)packet).data;
                    SSPObjUpdateInfoSimple info = new();
                    info.objID = data.objID;
                    info.dir = new Quaternion(data.dir.w, data.dir.x, data.dir.y, data.dir.z);
                    info.pos = new Vector(data.pos.x, data.pos.y, data.pos.z);
                    info.timestamp = data.timestamp;
                    info.throttle = data.throttle;
                    info.state = data.state;
                    g_pClient!.Send_FLPACKET_COMMON_UPDATEOBJECT(1, info);
                }
                break;

            case FLPACKET_COMMON_FIREWEAPON:
                {
                    CDAPFireWeapon p = (CDAPFireWeapon)packet;
                    XFireWeaponInfo info = new();
                    info.@object = p.@object;
                    info.target = new Vector(p.target.x, p.target.y, p.target.z);
                    info.hpIds.CopyFrom(p.hpIds);
                    g_pClient!.Send_FLPACKET_COMMON_FIREWEAPON(1, info);
                }
                break;

            case FLPACKET_COMMON_SETTARGET:
                {
                    CDAPSetTarget p = (CDAPSetTarget)packet;
                    XSetTarget info = new();
                    info.ship = p.ship;
                    info.target = p.target;
                    info.slot = p.slot;
                    info.subObjID = p.subObjID;
                    g_pClient!.Send_FLPACKET_COMMON_SETTARGET(1, info);
                }
                break;

            case FLPACKET_COMMON_CHATMSG:
                {
                    CDAPChatMsg p = (CDAPChatMsg)packet;
                    g_pChatClient!.DispatchChat(new CHAT_ID(1u), p.from, p.dataSize, p.data);
                }
                break;

            case FLPACKET_COMMON_ACTIVATEEQUIP:
                {
                    CDAPActivateEquip p = (CDAPActivateEquip)packet;
                    XActivateEquip info = new();
                    info.ship = p.ship;
                    info.id = p.id;
                    info.activate = p.activate;
                    g_pClient!.Send_FLPACKET_COMMON_ACTIVATEEQUIP(1, info);
                }
                break;

            case FLPACKET_COMMON_ACTIVATECRUISE:
                {
                    CDAPActivateCruise p = (CDAPActivateCruise)packet;
                    XActivateCruise info = new();
                    info.ship = p.ship;
                    info.activate = p.activate;
                    info.unknown05 = p.unknown25;
                    g_pClient!.Send_FLPACKET_COMMON_ACTIVATECRUISE(1, info);
                }
                break;

            case FLPACKET_COMMON_ACTIVATETHRUSTERS:
                {
                    CDAPActivateThrusters p = (CDAPActivateThrusters)packet;
                    XActivateThrusters info = new();
                    info.ship = p.ship;
                    info.activate = p.activate;
                    g_pClient!.Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(1, info);
                }
                break;

            case FLPACKET_COMMON_GOTRADELANE:
                {
                    CDAPGoTradelane p = (CDAPGoTradelane)packet;
                    XGoTradelane info = new();
                    info.ship = p.ship;
                    info.ring1 = p.ring1;
                    info.ring2 = p.ring2;
                    info.instant = p.instant;
                    g_pClient!.Send_FLPACKET_COMMON_GOTRADELANE(1, info);
                }
                break;

            case FLPACKET_COMMON_STOPTRADELANE:
                {
                    CDAPStopTradelane p = (CDAPStopTradelane)packet;
                    g_pClient!.Send_FLPACKET_COMMON_STOPTRADELANE(1, p.ship, p.ring1, p.ring2);
                }
                break;

            case FLPACKET_COMMON_JETTISONCARGO:
                {
                    CDAPJettisonCargo p = (CDAPJettisonCargo)packet;
                    XJettisonCargo info = new();
                    info.ship = p.ship;
                    info.slot = p.slot;
                    info.count = p.count;
                    g_pClient!.Send_FLPACKET_COMMON_JETTISONCARGO(1, info);
                }
                break;

            case FLPACKET_COMMON_TRACTOROBJECTS:
                {
                    CDAPTractorObjects p = (CDAPTractorObjects)packet;
                    XTractorObjects info = new();
                    info.ship = p.ship;
                    info.unknown04 = p.unknown24;
                    info.objects.CopyFrom(p.objects);
                    g_pClient!.Send_FLPACKET_COMMON_TRACTOROBJECTS(1, info);
                }
                break;

            case FLPACKET_COMMON_PLAYER_TRADE:
                HandlePlayerTrade((CDAPPlayerTrade)packet);
                break;

            case FLPACKET_COMMON_POP_UP_DIALOG:
                {
                    CDAPPopUpDialog p = (CDAPPopUpDialog)packet;
                    g_pClient!.Send_FLPACKET_COMMON_POP_UP_DIALOG(1, p.title, p.text, p.button);
                }
                break;

            case FLPACKET_COMMON_SET_WEAPON_GROUP:
                g_pClient!.Send_FLPACKET_COMMON_SET_WEAPON_GROUP(1, ((CDAPSetWeaponGroup)packet).groups);
                break;

            case FLPACKET_COMMON_SET_VISITED_STATE:
                g_pClient!.Send_FLPACKET_COMMON_SET_VISITED_STATE(1, ((CDAPSetVisitedState)packet).visits);
                break;

            case FLPACKET_COMMON_REQUEST_BEST_PATH:
                g_pClient!.Send_FLPACKET_COMMON_REQUEST_BEST_PATH(1, ((CDAPRequestBestPath)packet).path);
                break;

            case FLPACKET_COMMON_REQUEST_PLAYER_STATS:
                {
                    CDAPRequestPlayerStats p = (CDAPRequestPlayerStats)packet;
                    if (p.answer)
                    {
                        g_pClient!.Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(1, p.stats);
                    }
                }
                break;

            case FLPACKET_COMMON_REQUEST_GROUP_POSITIONS:
                {
                    CDAPRequestGroupPositions p = (CDAPRequestGroupPositions)packet;
                    g_pClient!.Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(1, p.positions);
                }
                break;

            case FLPACKET_COMMON_SET_MISSION_LOG:
                g_pClient!.Send_FLPACKET_COMMON_SET_MISSION_LOG(1, ((CDAPSetMissionLog)packet).log);
                break;

            case FLPACKET_COMMON_SET_INTERFACE_STATE:
                g_pClient!.Send_FLPACKET_COMMON_SET_INTERFACE_STATE(1, ((CDAPSetInterfaceState)packet).state);
                break;

            case FLPACKET_COMMON_REQUEST_RANK_LEVEL:
                g_pClient!.Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(1, ((CDAPRequestRankLevel)packet).level);
                break;

            case FLPACKET_SERVER_CONNECTRESPONSE:
                g_pClient!.nullsub(((CDAPConnectResponse)packet).unknown20);
                break;

            case FLPACKET_SERVER_LOGINRESPONSE:
                {
                    FLPACKET_LOGINRESPONSE info = HandlePacket_info;
                    info.unknown00 = ((CDAPLoginResponse)packet).unknown20;
                    g_pClient!.Send_FLPACKET_SERVER_LOGINRESPONSE(1, info);
                }
                break;

            case FLPACKET_SERVER_CHARACTERINFO:
                HandleCharacterInfo((CDAPCharacterInfo)packet, g_pClient, 1);
                break;

            case FLPACKET_SERVER_CHARSELECTVERIFIED:
                {
                    CDAPCharSelectVerified p = (CDAPCharSelectVerified)packet;
                    FLPACKET_CHARSELECTVERIFIED info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown08 = p.unknown28;
                    info.accepted = p.accepted;
                    g_pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(1, info);
                }
                break;

            case FLPACKET_SERVER_GFUPDATECHAR:
                g_pClient!.Send_FLPACKET_SERVER_GFUPDATECHAR(1, ((CDAPGFUpdateChar)packet).character);
                break;

            case FLPACKET_SERVER_GFCOMPLETECHARLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFDESTROYCHARACTER:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYCHARACTER(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_SETSTARTROOM:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SETSTARTROOM(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_CREATESHIP:
                {
                    CDAPCreateShip p = (CDAPCreateShip)packet;
                    CShipCreateInfo info = HandlePacket_info2;
                    GetCreateObject(p, info);
                    info.usingTradelane = p.unknown9C;
                    info.ownerPlayer = p.unknownBC;
                    info.groupID = p.unknownC4;
                    info.groupName = p.unknownC0;
                    info.rank = p.unknownC2;
                    info.throttle = p.unknownB8;
                    info.angularVelocity = new Vector(p.unknownAC.x, p.unknownAC.y, p.unknownAC.z);
                    info.velocity = new Vector(p.unknownA0.x, p.unknownA0.y, p.unknownA0.z);
                    info.flagged = p.unknownE8;
                    if (!SinglePlayer())
                    {
                        string? name = p.name == null ? null : Text.FromWide(p.name);
                        SetReputation(p.rep, p.firstName, p.secondName, name, p.affiliation, p.attitude);
                    }
                    g_pClient!.Send_FLPACKET_SERVER_CREATESHIP(1, info);
                    info.Clear();
                }
                break;

            case FLPACKET_SERVER_CREATESOLAR:
                {
                    CDAPCreateSolar p = (CDAPCreateSolar)packet;
                    CSolarCreateInfo info = HandlePacket_info3;
                    GetCreateObject(p, info);
                    info.destructible = p.unknown9C;
                    info.flagged = p.unknown9D;
                    if (!SinglePlayer())
                    {
                        SetReputation(p.rep, p.firstName, p.secondName, null, p.affiliation, p.attitude);
                    }
                    g_pClient!.Send_FLPACKET_SERVER_CREATESOLAR(1, info);
                    info.Clear();
                }
                break;

            case FLPACKET_SERVER_CREATELOOT:
                HandleCreateLoot((CDAPCreateLoot)packet);
                break;

            case FLPACKET_SERVER_CREATEMINE:
                {
                    CDAPCreateMine p = (CDAPCreateMine)packet;
                    FLPACKET_CREATEMINE info = new();
                    info.id = p.unknown20;
                    info.archID = p.unknown24;
                    info.ownerID = p.unknown28;
                    info.launcherID = p.unknown2C;
                    info.position = new Vector(p.unknown40.x, p.unknown40.y, p.unknown40.z);
                    info.orientation = new Quaternion(p.unknown30.w, p.unknown30.x, p.unknown30.y, p.unknown30.z);
                    info.velocity = new Vector(p.unknown4C.x, p.unknown4C.y, p.unknown4C.z);
                    info.angularVelocity = new Vector(p.unknown58.x, p.unknown58.y, p.unknown58.z);
                    info.unknown44 = p.unknown64;
                    g_pClient!.Send_FLPACKET_SERVER_CREATEMINE(1, info);
                }
                break;

            case FLPACKET_SERVER_CREATECOUNTER:
                {
                    CDAPCreateCounter p = (CDAPCreateCounter)packet;
                    FLPACKET_CREATEMINE info = new();
                    info.archID = p.unknown20;
                    info.id = p.unknown24;
                    info.unknown44 = p.unknown28;
                    info.ownerID = p.unknown2C;
                    info.launcherID = p.unknown30;
                    info.position = new Vector(p.unknown44.x, p.unknown44.y, p.unknown44.z);
                    info.orientation = new Quaternion(p.unknown34.w, p.unknown34.x, p.unknown34.y, p.unknown34.z);
                    info.velocity = new Vector(p.unknown50.x, p.unknown50.y, p.unknown50.z);
                    info.angularVelocity = new Vector(p.unknown5C.x, p.unknown5C.y, p.unknown5C.z);
                    g_pClient!.Send_FLPACKET_SERVER_CREATECOUNTER(1, info);
                }
                break;

            case FLPACKET_SERVER_CREATEGUIDED:
                {
                    CDAPCreateGuided p = (CDAPCreateGuided)packet;
                    FLPACKET_CREATEGUIDED info = new();
                    info.id = p.unknown38;
                    info.position = new Vector(p.unknown3C.x, p.unknown3C.y, p.unknown3C.z);
                    info.orientation = new Quaternion(p.unknown48.w, p.unknown48.x, p.unknown48.y, p.unknown48.z);
                    info.targetID = p.unknown30;
                    info.targetSubObj = p.unknown34;
                    info.archID = p.unknown24;
                    info.unknown2C = p.unknown20;
                    info.ownerID = p.unknown28;
                    info.launcherID = p.unknown2C;
                    g_pClient!.Send_FLPACKET_SERVER_CREATEGUIDED(1, info);
                }
                break;

            case FLPACKET_SERVER_EXPLODEASTEROIDMINE:
                {
                    CDAPExplodeAsteroidMine p = (CDAPExplodeAsteroidMine)packet;
                    FLPACKET_EXPLODEASTEROIDMINE info = new();
                    info.id = p.unknown20;
                    info.position = new Vector(p.unknown24.x, p.unknown24.y, p.unknown24.z);
                    g_pClient!.Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(1, info);
                }
                break;

            case FLPACKET_SERVER_DAMAGEOBJECT:
                HandleDamageObject((CDAPDamageSpaceObj)packet, g_pClient, 1);
                break;

            case FLPACKET_SERVER_DESTROYOBJECT:
                {
                    CDAPDestroyObject p = (CDAPDestroyObject)packet;
                    FLPACKET_DESTROYOBJECT info = HandlePacket_info4;
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    g_pClient!.Send_FLPACKET_SERVER_DESTROYOBJECT(1, info);
                }
                break;

            case FLPACKET_SERVER_ACTIVATEOBJECT:
                {
                    CDAPActivateObject p = (CDAPActivateObject)packet;
                    FLPACKET_ACTIVATEOBJECT info = HandlePacket_info5;
                    info.id = p.unknown20;
                    info.active = p.unknown24 != 0;
                    info.index = p.unknown28;
                    g_pClient!.Send_FLPACKET_SERVER_ACTIVATEOBJECT(1, info);
                }
                break;

            case FLPACKET_SERVER_ITEMTRACTORED:
                {
                    CDAPItemTractored p = (CDAPItemTractored)packet;
                    FLPACKET_ITEMTRACTORED info = new();
                    info.loot = p.unknown20;
                    info.ship = p.unknown24;
                    info.tractor = p.unknown28;
                    info.count = p.unknown2A;
                    g_pClient!.Send_FLPACKET_SERVER_ITEMTRACTORED(1, info);
                }
                break;

            case FLPACKET_SERVER_REPAIROBJECT:
                {
                    CDAPRepairObject p = (CDAPRepairObject)packet;
                    FLPACKET_REPAIROBJECT info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = (ushort)p.unknown24;
                    info.unknown08 = p.unknown28;
                    g_pClient!.Send_FLPACKET_SERVER_REPAIROBJECT(1, info);
                }
                break;

            case FLPACKET_SERVER_SETHULLSTATUS:
                g_pClient!.Send_FLPACKET_SERVER_SETHULLSTATUS(1, ((CDAPFloatPacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETCOLLISIONGROUPS:
                g_pClient!.Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(1, ((CDAPCollisionGroupList)packet).groups);
                break;

            case FLPACKET_SERVER_SETGUIDEDTARGET:
                {
                    CDAPSetGuidedTarget p = (CDAPSetGuidedTarget)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SETGUIDEDTARGET(1, p.unknown20, p.unknown24, p.unknown28);
                }
                break;

            case FLPACKET_SERVER_BURNFUSE:
                {
                    CDAPBurnFuse p = (CDAPBurnFuse)packet;
                    FLPACKET_BURNFUSE info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown08 = p.unknown28;
                    info.unknown0C = p.unknown2C;
                    info.unknown10 = p.unknown30;
                    info.unknown14 = p.unknown34;
                    info.unknown18 = p.unknown38;
                    g_pClient!.Send_FLPACKET_SERVER_BURNFUSE(1, info);
                }
                break;

            case FLPACKET_SERVER_FORMATION_UPDATE:
                {
                    CDAPFormationUpdate p = (CDAPFormationUpdate)packet;
                    Vector offset = new Vector(p.unknown24.x, p.unknown24.y, p.unknown24.z);
                    g_pClient!.Send_FLPACKET_SERVER_FORMATION_UPDATE(1, p.unknown20, ref offset);
                }
                break;

            case FLPACKET_SERVER_SETDIRECTIVE:
                {
                    FLPACKET_SETDIRECTIVE info = ((CDAPSetDirective)packet).directive;
                    g_pClient!.Send_FLPACKET_SERVER_SETDIRECTIVE(1, ref info);
                }
                break;

            case FLPACKET_SERVER_USE_ITEM:
                {
                    CDAPUseItem p = (CDAPUseItem)packet;
                    FLPACKET_USEITEM info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown06 = p.unknown26;
                    g_pClient!.Send_FLPACKET_SERVER_USE_ITEM(1, info);
                }
                break;

            case FLPACKET_SERVER_MARKOBJ:
                {
                    CDAPMarkObj p = (CDAPMarkObj)packet;
                    g_pClient!.Send_FLPACKET_SERVER_MARKOBJ(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_MISCOBJUPDATE:
                HandleMiscObjUpdate((CDAPMiscObjUpdate)packet);
                break;

            case FLPACKET_SERVER_OBJECTCARGOUPDATE:
                {
                    CDAPObjectCargoUpdate p = (CDAPObjectCargoUpdate)packet;
                    EquipDesc item = new();
                    item.set_id(p.unknown28);
                    item.set_arch_id(p.unknown24);
                    item.set_count(p.unknown2A);
                    item.set_status(p.unknown2C);
                    item.make_internal();
                    item.set_equipped(false);
                    item.set_temporary(p.unknown30 != 0);
                    g_pClient!.Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(1, p.unknown20, item);
                }
                break;

            case FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE:
                {
                    CDAPRemoteObjectCargoUpdate p = (CDAPRemoteObjectCargoUpdate)packet;
                    EquipDescVector cargo = new();
                    GetEquipDescs(p.equipment, cargo);
                    g_pClient!.Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(1, p.unknown28, cargo, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_SCANNOTIFY:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SCANNOTIFY(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_LAUNCH:
                {
                    CDAPLaunch p = (CDAPLaunch)packet;
                    FLPACKET_LAUNCH info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown08 = p.unknown28;
                    info.unknown0C = new Quaternion(p.unknown38.w, p.unknown38.x, p.unknown38.y, p.unknown38.z);
                    info.unknown1C = new Vector(p.unknown2C.x, p.unknown2C.y, p.unknown2C.z);
                    g_pClient!.Send_FLPACKET_SERVER_LAUNCH(1, info);
                }
                break;

            case FLPACKET_SERVER_LAND:
                {
                    CDAPValueTripletPacket p = (CDAPValueTripletPacket)packet;
                    FLPACKET_LAND info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown08 = p.unknown28;
                    g_pClient!.Send_FLPACKET_SERVER_LAND(1, info);
                }
                break;

            case FLPACKET_SERVER_SYSTEM_SWITCH_OUT:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    FLPACKET_SYSTEM_SWITCH_OUT info = HandlePacket_info6;
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    g_pClient!.Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(1, info);
                }
                break;

            case FLPACKET_SERVER_SYSTEM_SWITCH_IN:
                {
                    CDAPSystemSwitchIn p = (CDAPSystemSwitchIn)packet;
                    FLPACKET_SYSTEM_SWITCH_IN info = HandlePacket_info7;
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown08 = new Vector(p.unknown28.x, p.unknown28.y, p.unknown28.z);
                    info.unknown14 = new Quaternion(p.unknown34.w, p.unknown34.x, p.unknown34.y, p.unknown34.z);
                    g_pClient!.Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(1, info);
                }
                break;

            case FLPACKET_SERVER_REQUESTCREATESHIPRESP:
                {
                    CDAPRequestCreateShipResp p = (CDAPRequestCreateShipResp)packet;
                    g_pClient!.Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_SETSHIPARCH:
                g_pClient!.Send_FLPACKET_SERVER_SETSHIPARCH(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETEQUIPMENT:
                {
                    EquipDescVector equipment = new();
                    GetEquipDescs(((CDAPEquipListPacket)packet).equipment, equipment);
                    g_pClient!.Send_FLPACKET_SERVER_SETEQUIPMENT(1, equipment);
                }
                break;

            case FLPACKET_SERVER_SETCARGO:
                {
                    EquipDescVector cargo = new();
                    GetEquipDescs(((CDAPEquipListPacket)packet).equipment, cargo);
                    g_pClient!.Send_FLPACKET_SERVER_SETCARGO(1, cargo);
                }
                break;

            case FLPACKET_SERVER_SETADDITEM:
                {
                    CDAPSetAddItem p = (CDAPSetAddItem)packet;
                    EquipDesc item = new();
                    item.set_arch_id(p.unknown20);
                    item.set_id((ushort)p.unknown30);
                    item.set_count((int)p.unknown24);
                    item.set_status(p.unknown34);
                    item.set_equipped(p.unknown38);
                    item.set_temporary(p.unknown39);
                    if (p.hardpointLength > 0)
                    {
                        item.set_hardpoint(CRuntime.FromAnsi(p.hardpoint));
                    }
                    else
                    {
                        item.make_internal();
                    }
                    g_pClient!.Send_FLPACKET_SERVER_SETADDITEM(1, p.unknown2C, item);
                }
                break;

            case FLPACKET_SERVER_SETREMOVEITEM:
                {
                    CDAPValueTripletPacket p = (CDAPValueTripletPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SETREMOVEITEM(1, p.unknown28, (ushort)p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_SETCASH:
                g_pClient!.Send_FLPACKET_SERVER_SETCASH(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETREPUTATION:
                HandleSetReputation((CDAPSetReputation)packet);
                break;

            case FLPACKET_SERVER_ADJUSTATTITUDE:
                {
                    CDAPAdjustAttitude p = (CDAPAdjustAttitude)packet;
                    FLPACKET_ADJUSTATTITUDE info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    g_pClient!.Send_FLPACKET_SERVER_ADJUSTATTITUDE(1, info);
                }
                break;

            case FLPACKET_SERVER_SETGROUPFEELINGS:
                HandleSetGroupFeelings((CDAPSetGroupFeelings)packet);
                break;

            case FLPACKET_SERVER_REQUESTSPACESCRIPT:
                HandleRequestSpaceScript((CDAPRequestSpaceScript)packet);
                break;

            case FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE:
                {
                    CDAPSetMissionObjectiveState p = (CDAPSetMissionObjectiveState)packet;
                    FLPACKET_SETMISSIONOBJECTIVESTATE info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = (byte)p.unknown24;
                    info.unknown08 = p.unknown28;
                    g_pClient!.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(1, info);
                }
                break;

            case FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE:
                {
                    CDAPReplaceMissionObjective p = (CDAPReplaceMissionObjective)packet;
                    FLPACKET_REPLACEMISSIONOBJECTIVE info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown20 = (byte)p.unknown24;
                    info.text.CopyFrom(p.text);
                    g_pClient!.Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(1, info);
                }
                break;

            case FLPACKET_SERVER_SETMISSIONOBJECTIVES:
                HandleSetMissionObjectives((CDAPSetMissionObjectives)packet);
                break;

            case FLPACKET_SERVER_SET_MISSION_MESSAGE:
                {
                    CDAPSetMissionMessage p = (CDAPSetMissionMessage)packet;
                    FLPACKET_SETMISSIONMESSAGE info = new();
                    info.text.CopyFrom(p.text);
                    info.unknown18 = p.unknown28;
                    g_pClient!.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(1, info);
                }
                break;

            case FLPACKET_SERVER_SET_STORY_CUE:
                g_pClient!.Send_FLPACKET_SERVER_SET_STORY_CUE(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETNUMKILLS:
                g_pClient!.Send_FLPACKET_SERVER_SETNUMKILLS(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETMISSIONSUCCESSES:
                g_pClient!.Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SETMISSIONFAILURES:
                g_pClient!.Send_FLPACKET_SERVER_SETMISSIONFAILURES(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_MISSIONSAVEA:
                g_pClient!.Send_FLPACKET_SERVER_MISSIONSAVEA(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_REQUEST_RETURNED:
                {
                    CDAPRequestReturned p = (CDAPRequestReturned)packet;
                    g_pClient!.Send_FLPACKET_SERVER_REQUEST_RETURNED(1, p.unknown20, p.unknown24, p.unknown25, p.unknown26);
                }
                break;

            case FLPACKET_SERVER_CFGINTERFACENOTIFICATION:
                {
                    CDAPCfgInterfaceNotification p = (CDAPCfgInterfaceNotification)packet;
                    FLPACKET_CFGINTERFACENOTIFICATION info = new();
                    info.unknown00 = p.unknown20;
                    info.unknown04 = p.unknown24;
                    info.unknown08 = (byte)(p.unknown28 != 0 ? 1 : 0);
                    g_pClient!.Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(1, info);
                }
                break;

            case FLPACKET_SERVER_SET_CAMERA:
                {
                    CDAPSetCamera p = (CDAPSetCamera)packet;
                    FLPACKET_SETCAMERA info = new();
                    info.unknown00 = new Vector(p.unknown20.x, p.unknown20.y, p.unknown20.z);
                    info.unknown0C = new Quaternion(p.unknown2C.w, p.unknown2C.x, p.unknown2C.y, p.unknown2C.z);
                    info.unknown1C = p.unknown3C;
                    info.unknown20 = p.unknown40;
                    g_pClient!.Send_FLPACKET_SERVER_SET_CAMERA(1, info);
                }
                break;

            case FLPACKET_SERVER_REVERT_CAMERA:
                g_pClient!.Send_FLPACKET_SERVER_REVERT_CAMERA(1);
                break;

            case FLPACKET_SERVER_LOADHINT:
                g_pClient!.Send_FLPACKET_SERVER_LOADHINT(1, ((CDAPLoadHint)packet).hint);
                break;

            case FLPACKET_SERVER_SENDCOMM:
                {
                    CDAPSendComm p = (CDAPSendComm)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SENDCOMM(1, p.unknown20, p.unknown24, p.unknown28, p.costume, p.unknown60, p.lines,
                        p.lineCount, p.unknown6C, p.unknown70, false);
                }
                break;

            case FLPACKET_SERVER_SENDNNMESSAGE:
                g_pClient!.Send_FLPACKET_SERVER_SENDNNMESSAGE(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_SET_MUSIC:
                {
                    CDAPSetMusic p = (CDAPSetMusic)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SET_MUSIC(1, p.unknown20, p.unknown24, p.unknown28, p.unknown2C, p.unknown30, p.unknown34);
                }
                break;

            case FLPACKET_SERVER_CANCEL_MUSIC:
                g_pClient!.Send_FLPACKET_SERVER_CANCEL_MUSIC(1);
                break;

            case FLPACKET_SERVER_PLAY_SOUND_EFFECT:
                g_pClient!.Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_PLAYERLIST:
                {
                    CDAPPlayerList p = (CDAPPlayerList)packet;
                    switch (p.unknown20)
                    {
                        case 0:
                            g_pClient!.Send_FLPACKET_SERVER_PLAYERLIST_2(1);
                            break;

                        case 1:
                            {
                                string? name = p.name == null ? null : Text.FromWide(p.name);
                                g_pClient!.Send_FLPACKET_SERVER_PLAYERLIST(1, name, p.unknown28, (sbyte)(p.unknown2C != 0 ? 1 : 0));
                            }
                            break;

                        case 2:
                            g_pClient!.PlayerIsLeavingServer(1, p.unknown28);
                            break;
                    }
                }
                break;

            case FLPACKET_SERVER_GFSCRIPTBEHAVIOR:
                g_pClient!.Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(1, ((CDAPGFScriptBehavior)packet).behavior);
                break;

            case FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER:
                g_pClient!.Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(1, ((CDAPGFUpdateMissionComputer)packet).mission);
                break;

            case FLPACKET_SERVER_GFUPDATENEWSBROADCAST:
                g_pClient!.Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(1, ((CDAPGFUpdateNewsBroadcast)packet).news);
                break;

            case FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT:
                g_pClient!.Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(1, ((CDAPGFUpdateAmbientScript)packet).script);
                break;

            case FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE:
                g_pClient!.Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(1, ((CDAPGFMissionVendorAcceptance)packet).acceptance);
                break;

            case FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY:
                g_pClient!.Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(1, ((CDAPGFMissionVendorWhyEmpty)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(1, ((CDAPValuePacket)packet).unknown20);
                break;

            case FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYNEWSBROADCAST:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(1, p.unknown20, p.unknown24);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(1, p.unknown20, p.unknown24);
                }
                break;
        }

        packet.Release();
    }

    public bool HandleCharacterInfo(CDAPCharacterInfo? packet, IClient? client, uint client_id)
    {
        FLPACKET_CHARACTERINFO info = new();
        foreach (CDAPCharacterInfo.Character? source in packet!.characters)
        {
            if (source == null)
            {
                continue;
            }

            CCharacterSet.CharacterInfo character = new CCharacterSet.CharacterInfo();
            character.id = source.id;
            character.unknown200 = source.unknown200 != 0;
            character.unknown201 = source.unknown201 != 0;
            character.inUse = source.inUse != 0;
            character.name = source.name;
            character.description = source.description;
            character.unknown224 = source.unknown224;
            character.unknown228 = source.unknown228;
            character.unknown22C = source.unknown22C;
            character.unknown230 = source.unknown230;
            character.unknown234 = source.unknown234;
            character.unknown238 = source.unknown254;
            character.unknown23C = source.unknown25C;
            character.unknown240 = source.unknown258;
            character.unknown244 = source.unknown250;
            character.unknown260 = source.unknown238;
            character.unknown264 = source.unknown23C;
            character.unknown268 = source.unknown240;
            character.unknown26C = source.unknown244;
            character.unknown270 = source.unknown248;
            if (source.costume != null)
            {
                GetCostume(ref character.costume, source.costume);
            }
            if (source.commCostume != null)
            {
                GetCostume(ref character.commCostume, source.commCostume);
            }

            foreach (PacketEquipItem? item in source.equipment.GetItems())
            {
                EquipDesc desc = new();
                desc.set_arch_id(item!.archID);
                desc.set_count(item.count);
                desc.set_id(item.id);
                desc.set_equipped(item.equipped);
                desc.set_status(item.status);
                desc.set_temporary(item.unknown0F);
                desc.set_hardpoint(CRuntime.FromAnsi(item.hardpoint));
                character.equipment.equip.push_back(desc);
            }
            character.collisionGroups.CopyFrom(source.collisionGroups);

            info.characters.append(character);
        }
        info.unknown14 = packet.unknown20;

        client!.Send_FLPACKET_SERVER_CHARACTERINFO(client_id, info);
        info.Delete();
        return true;
    }

    public bool HandleDamageObject(CDAPDamageSpaceObj? packet, IClient? client, uint client_id)
    {
        if (packet == null)
        {
            return false;
        }

        DamageList damage = new();
        packet.GetDamage(damage);
        client!.Send_FLPACKET_SERVER_DAMAGEOBJECT(client_id, packet.unknown20, damage);
        return true;
    }
}

internal static partial class FLClientPacketHandler_cpp
{
    internal const uint COSTUME_ACCESSORIES = 8;

    internal static void GetCostume(ref Costume costume, PacketCostume from)
    {
        costume.head = from.head;
        costume.body = from.body;
        costume.leftHand = from.leftHand;
        costume.rightHand = from.rightHand;
        costume.accessories = (int)(COSTUME_ACCESSORIES < from.accessories ? COSTUME_ACCESSORIES : from.accessories);
        for (int i = 0; i < costume.accessories; i++)
        {
            costume.accessory[i] = from.accessory![i];
        }
    }

    internal static void GetEquipDescs(PacketEquipList list, EquipDescVector equipment)
    {
        StdList<PacketEquipItem?> items = list.GetItems();
        equipment.equip.reserve(items.size());
        foreach (PacketEquipItem? item in items)
        {
            if (item != null)
            {
                EquipDesc desc = new();
                GetEquipDesc(desc, item);
                equipment.equip.push_back(desc);
            }
        }
    }

    internal static void GetCreateObject(CDAPCreateObjectPacket? packet, CEqObjCreateInfo info)
    {
        info.id = packet!.id;
        info.archID = packet.archID;
        info.@base = packet.unknown28;
        info.vibe = packet.rep;
        GetCostume(ref info.costume, packet.costume);
        info.voiceID = packet.voiceID;
        info.hitPts = packet.hitPoints;
        info.unknown6C = packet.unknown6C;
        info.pos = new Vector(packet.pos.x, packet.pos.y, packet.pos.z);
        info.orientation = new Quaternion(packet.dir.w, packet.dir.x, packet.dir.y, packet.dir.z);
        foreach (PacketEquipItem? item in packet.equipment.GetItems())
        {
            EquipDesc desc = new();
            GetEquipDesc(desc, item!);
            info.equipment.equip.push_back(desc);
        }
        info.collisionGroups.CopyFrom(packet.groups);
        info.damage.CopyFrom(packet.damage);
    }

    internal static void SetReputation(int vibe, FmtStr firstName, FmtStr secondName, string? name, uint affiliation, float attitude)
    {
        Reputation.Vibe.EnsureExists(vibe);
        Reputation.Vibe.SetName(vibe, firstName, secondName, name);
        Reputation.Vibe.SetAffiliation(vibe, affiliation, false);
        Reputation.Vibe.SetAttitudeTowardsPlayer(vibe, attitude);
    }

    internal static StdVector<FLPACKET_REPRELATION> GetRelations(StdList<FLPACKET_REPRELATION> list)
    {
        StdVector<FLPACKET_REPRELATION> relations = new();
        relations.reserve(list.size());
        foreach (ref FLPACKET_REPRELATION relation in list)
        {
            relations.push_back(relation);
        }
        return relations;
    }

    internal static void HandlePlayerTrade(CDAPPlayerTrade? p)
    {
        switch (p!.unknown20)
        {
            case PLAYERTRADE_INITIATE:
                g_pClient!.PlayerInitiateTrade(1, p.unknown28);
                break;

            case PLAYERTRADE_TERMINATE:
                g_pClient!.PlayerTradeTarget(1, p.unknown24);
                break;

            case PLAYERTRADE_ACCEPT:
                g_pClient!.PlayerAcceptTrade(1, p.unknown28, p.unknown30);
                break;

            case PLAYERTRADE_SET_MONEY:
                g_pClient!.PlayerSetTradeMoney(1, p.unknown28, p.unknown2C);
                break;

            case PLAYERTRADE_ADD_EQUIP:
                {
                    EquipDesc item = new();
                    item.set_arch_id(p.unknown34);
                    item.set_count((int)p.unknown38);
                    item.set_status(p.unknown3C);
                    item.set_id(p.unknown40);
                    g_pClient!.PlayerAddTradeEquip(1, p.unknown28, item);
                }
                break;

            case PLAYERTRADE_DEL_EQUIP:
                {
                    EquipDesc item = new();
                    item.set_arch_id(p.unknown34);
                    item.set_count((int)p.unknown38);
                    item.set_id(p.unknown40);
                    g_pClient!.PlayerRemoveTradeEquip(1, p.unknown28, item);
                }
                break;

            case PLAYERTRADE_REQUEST:
                g_pClient!.PlayerRequestTrade(1, p.unknown28);
                break;

            case PLAYERTRADE_STOP_REQUEST:
                g_pClient!.PlayerStopTradeRequest(1, p.unknown28);
                break;
        }
    }

    internal static void HandleCreateLoot(CDAPCreateLoot? p)
    {
        if (p!.items.empty())
        {
            return;
        }

        FLPACKET_CREATELOOT_ITEM[] items = Arrays.New<FLPACKET_CREATELOOT_ITEM>(p.items.size());
        int @out = 0;
        foreach (ref CDAPCreateLoot.Item item in p.items)
        {
            items[@out].id = item.unknown00;
            items[@out].contentsArchID = item.unknown04;
            items[@out].contentsHitPts = item.unknown08;
            items[@out].units = item.unknown0C;
            items[@out].archID = item.unknown10;
            items[@out].hitPts = item.unknown14;
            items[@out].name = item.unknown18;
            items[@out].position = new Vector(item.unknown1C.x, item.unknown1C.y, item.unknown1C.z);
            items[@out].velocity = new Vector(item.unknown28.x, item.unknown28.y, item.unknown28.z);
            items[@out].orientation = new Quaternion(item.unknown34.w, item.unknown34.x, item.unknown34.y, item.unknown34.z);
            items[@out].flagged = item.unknown44;
            items[@out].temporary = item.unknown45;
            ++@out;
        }

        FLPACKET_CREATELOOT info = new();
        info.ownerID = p.unknown20;
        info.unknown04 = p.unknown24;
        info.count = (byte)items.Length;
        info.items = items;
        g_pClient!.Send_FLPACKET_SERVER_CREATELOOT(1, info);
    }

    internal static void HandleSetReputation(CDAPSetReputation? p)
    {
        FLPACKET_SETREPUTATION info = new();
        info.vibe = (int)p!.target;
        info.attitude = p.unknown30;
        info.affiliation = p.affiliation;
        info.rank = 0;
        info.firstName.CopyFrom(p.firstName);
        info.secondName.CopyFrom(p.secondName);
        if (p.name != null)
        {
            int i = 0;
            for (; i < info.name.Length - 1 && p.name[i] != 0; i++)
            {
                info.name[i] = p.name[i];
            }
            info.name[i] = 0;
        }

        StdVector<FLPACKET_REPRELATION> relations = GetRelations(p.relations);
        info.relationCount = (byte)relations.size();
        info.relations = relations.empty() ? null : relations.data().ToArray();
        g_pClient!.Send_FLPACKET_SERVER_SETREPUTATION(1, info);
    }

    internal static void HandleSetGroupFeelings(CDAPSetGroupFeelings? p)
    {
        FLPACKET_SETGROUPFEELINGS info = new();
        if (p!.name != null)
        {
            string name = CRuntime.FromAnsi(p.name);
            uint count = 16 - 1 < p.nameLength ? 16 - 1 : p.nameLength;
            info.name = name.Length > count ? name.Substring(0, (int)count) : name;
        }

        StdVector<FLPACKET_REPRELATION> relations = GetRelations(p.relations);
        info.relationCount = (byte)relations.size();
        info.relations = relations.empty() ? null : relations.data().ToArray();
        g_pClient!.Send_FLPACKET_SERVER_SETGROUPFEELINGS(1, info);
    }

    internal static void HandleSetMissionObjectives(CDAPSetMissionObjectives? p)
    {
        FLPACKET_SETMISSIONOBJECTIVES info = new();
        info.unknown00 = p!.unknown20;
        info.unknown0C.CopyFrom(p.unknown28);
        info.unknown24.CopyFrom(p.unknown30);
        info.unknown3C = (byte)p.unknown24;

        FLPACKET_MISSIONOBJECTIVE[] objectives = Arrays.New<FLPACKET_MISSIONOBJECTIVE>(p.objectives.size());
        int @out = 0;
        foreach (CDAPSetMissionObjectives.Objective? objective in p.objectives)
        {
            objectives[@out].unknown18 = objective!.unknown00;
            objectives[@out].text.CopyFrom(objective.text);
            ++@out;
        }
        info.objectiveCount = (uint)objectives.Length;
        info.objectives = objectives.Length == 0 ? null : objectives;
        g_pClient!.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(1, info);
    }

    internal static void HandleRequestSpaceScript(CDAPRequestSpaceScript? p)
    {
        FLPACKET_REQUESTSPACESCRIPT info = new();
        info.unknown000 = p!.unknown20;
        info.unknown108 = p.unknown28;
        info.unknown114 = p.unknown34 ? 1 : 2;
        if (p.script != null)
        {
            info.script = CRuntime.FromAnsi(p.script);
        }
        g_pClient!.Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(1, info);
    }

    internal static void HandleMiscObjUpdate(CDAPMiscObjUpdate? p)
    {
        if ((p!.flags & MISCOBJ_UNKNOWN54) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_2(1, p.unknown28, p.unknown54);
        }
        if ((p.flags & MISCOBJ_UNKNOWN34) != 0)
        {
            if ((p.flags & MISCOBJ_UNKNOWN24) != 0)
            {
                g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_4(1, p.unknown24, p.unknown34);
            }
            else
            {
                g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_6(1, p.unknown28, p.unknown34);
            }
        }
        if ((p.flags & MISCOBJ_UNKNOWN38) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(1, p.unknown38, p.unknown3C);
        }
        if ((p.flags & MISCOBJ_UNKNOWN40) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE(1, p.unknown40);
        }
        if ((p.flags & MISCOBJ_UNKNOWN2C) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_3(1, p.unknown24, p.unknown2C);
        }
        if ((p.flags & MISCOBJ_UNKNOWN30) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_5(1, p.unknown24, p.unknown30);
        }
        if ((p.flags & MISCOBJ_UNKNOWN58) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_8(1, p.unknown58);
        }
    }
}
