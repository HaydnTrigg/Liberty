
namespace Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.FLClientPacketHandler_cpp;
using static Liberty.Game.Network.Client.Globals;

public partial class IServerImpl
{
    private static FLPACKET_LOGINRESPONSE loginResponseInfo = new();

    private static CShipCreateInfo shipCreateInfo = new();

    private static CSolarCreateInfo solarCreateInfo = new();

    private static FLPACKET_DESTROYOBJECT destroyObjectInfo = new();

    private static FLPACKET_ACTIVATEOBJECT activateObjectInfo = new();

    private static FLPACKET_SYSTEM_SWITCH_OUT switchOutInfo = new();

    private static FLPACKET_SYSTEM_SWITCH_IN switchInInfo = new();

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
                    info.disrupted = p.disrupted;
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
                    g_pClient!.Send_FLPACKET_COMMON_STOPTRADELANE(1, p.ship, p.ring1);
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
                    info.tractor = p.tractor;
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
                g_pClient!.ConnectResponse(((CDAPConnectResponse)packet).value);
                break;

            case FLPACKET_SERVER_LOGINRESPONSE:
                {
                    FLPACKET_LOGINRESPONSE info = loginResponseInfo;
                    info.result = ((CDAPLoginResponse)packet).response;
                    g_pClient!.Send_FLPACKET_SERVER_LOGINRESPONSE(1, info);
                }
                break;

            case FLPACKET_SERVER_CHARACTERINFO:
                HandleCharacterInfo((CDAPCharacterInfo)packet);
                break;

            case FLPACKET_SERVER_CHARSELECTVERIFIED:
                {
                    CDAPCharSelectVerified p = (CDAPCharSelectVerified)packet;
                    FLPACKET_CHARSELECTVERIFIED info = new();
                    info.vibe = p.reputation;
                    info.accepted = p.accepted;
                    g_pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(1, info);
                }
                break;

            case FLPACKET_SERVER_GFUPDATECHAR:
                g_pClient!.Send_FLPACKET_SERVER_GFUPDATECHAR(1, ((CDAPGFUpdateChar)packet).character);
                break;

            case FLPACKET_SERVER_GFCOMPLETECHARLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_GFDESTROYCHARACTER:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYCHARACTER(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_SETSTARTROOM:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SETSTARTROOM(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_CREATESHIP:
                {
                    CDAPCreateShip p = (CDAPCreateShip)packet;
                    CShipCreateInfo info = shipCreateInfo;
                    GetCreateObject(p, info);
                    info.usingTradelane = p.usingTradelane;
                    info.ownerPlayer = p.ownerPlayer;
                    info.groupID = p.groupID;
                    info.rank = p.rank;
                    info.velocity = new Vector(p.velocity.x, p.velocity.y, p.velocity.z);
                    info.flagged = p.flagged;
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
                    CSolarCreateInfo info = solarCreateInfo;
                    GetCreateObject(p, info);
                    info.flagged = p.flagged;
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
                    info.id = p.id;
                    info.archID = p.archID;
                    info.ownerID = p.ownerID;
                    info.launcherID = p.launcherID;
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
                    info.velocity = new Vector(p.velocity.x, p.velocity.y, p.velocity.z);
                    info.angularVelocity = new Vector(p.angularVelocity.x, p.angularVelocity.y, p.angularVelocity.z);
                    g_pClient!.Send_FLPACKET_SERVER_CREATEMINE(1, info);
                }
                break;

            case FLPACKET_SERVER_CREATECOUNTER:
                {
                    CDAPCreateCounter p = (CDAPCreateCounter)packet;
                    FLPACKET_CREATEMINE info = new();
                    info.archID = p.archID;
                    info.id = p.id;
                    info.ownerID = p.ownerID;
                    info.launcherID = p.launcherID;
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
                    info.velocity = new Vector(p.velocity.x, p.velocity.y, p.velocity.z);
                    info.angularVelocity = new Vector(p.angularVelocity.x, p.angularVelocity.y, p.angularVelocity.z);
                    g_pClient!.Send_FLPACKET_SERVER_CREATECOUNTER(1, info);
                }
                break;

            case FLPACKET_SERVER_CREATEGUIDED:
                {
                    CDAPCreateGuided p = (CDAPCreateGuided)packet;
                    FLPACKET_CREATEGUIDED info = new();
                    info.id = p.id;
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
                    info.targetID = p.targetID;
                    info.targetSubObj = p.targetSubObj;
                    info.archID = p.archID;
                    info.ownerID = p.ownerID;
                    info.launcherID = p.launcherID;
                    g_pClient!.Send_FLPACKET_SERVER_CREATEGUIDED(1, info);
                }
                break;

            case FLPACKET_SERVER_EXPLODEASTEROIDMINE:
                {
                    CDAPExplodeAsteroidMine p = (CDAPExplodeAsteroidMine)packet;
                    FLPACKET_EXPLODEASTEROIDMINE info = new();
                    info.id = p.asteroid;
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    g_pClient!.Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(1, info);
                }
                break;

            case FLPACKET_SERVER_DAMAGEOBJECT:
                HandleDamageObject((CDAPDamageSpaceObj)packet);
                break;

            case FLPACKET_SERVER_DESTROYOBJECT:
                {
                    CDAPDestroyObject p = (CDAPDestroyObject)packet;
                    FLPACKET_DESTROYOBJECT info = destroyObjectInfo;
                    info.id = p.@object;
                    info.type = p.destroyType;
                    g_pClient!.Send_FLPACKET_SERVER_DESTROYOBJECT(1, info);
                }
                break;

            case FLPACKET_SERVER_ACTIVATEOBJECT:
                {
                    CDAPActivateObject p = (CDAPActivateObject)packet;
                    FLPACKET_ACTIVATEOBJECT info = activateObjectInfo;
                    info.id = p.id;
                    info.active = p.active != 0;
                    info.index = p.index;
                    g_pClient!.Send_FLPACKET_SERVER_ACTIVATEOBJECT(1, info);
                }
                break;

            case FLPACKET_SERVER_ITEMTRACTORED:
                {
                    CDAPItemTractored p = (CDAPItemTractored)packet;
                    FLPACKET_ITEMTRACTORED info = new();
                    info.loot = p.loot;
                    info.ship = p.ship;
                    info.tractor = p.tractor;
                    info.count = p.count;
                    g_pClient!.Send_FLPACKET_SERVER_ITEMTRACTORED(1, info);
                }
                break;

            case FLPACKET_SERVER_SETHULLSTATUS:
                g_pClient!.Send_FLPACKET_SERVER_SETHULLSTATUS(1, ((CDAPFloatPacket)packet).value);
                break;

            case FLPACKET_SERVER_SETCOLLISIONGROUPS:
                g_pClient!.Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(1, ((CDAPCollisionGroupList)packet).groups);
                break;

            case FLPACKET_SERVER_BURNFUSE:
                {
                    CDAPBurnFuse p = (CDAPBurnFuse)packet;
                    FLPACKET_BURNFUSE info = new();
                    info.inflictor = p.inflictor;
                    info.@object = p.@object;
                    info.fuseId = p.fuse;
                    info.subObj = p.subObj;
                    info.time = p.fuseTime;
                    info.lifetime = p.lifetime;
                    info.ignite = p.lit;
                    g_pClient!.Send_FLPACKET_SERVER_BURNFUSE(1, info);
                }
                break;

            case FLPACKET_SERVER_FORMATION_UPDATE:
                {
                    CDAPFormationUpdate p = (CDAPFormationUpdate)packet;
                    Vector offset = new Vector(p.offset.x, p.offset.y, p.offset.z);
                    g_pClient!.Send_FLPACKET_SERVER_FORMATION_UPDATE(1, p.ship, ref offset);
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
                    info.ship = p.ship;
                    info.id = p.id;
                    info.count = p.count;
                    g_pClient!.Send_FLPACKET_SERVER_USE_ITEM(1, info);
                }
                break;

            case FLPACKET_SERVER_MARKOBJ:
                {
                    CDAPMarkObj p = (CDAPMarkObj)packet;
                    g_pClient!.Send_FLPACKET_SERVER_MARKOBJ(1, p.@object, p.mark);
                }
                break;

            case FLPACKET_SERVER_MISCOBJUPDATE:
                HandleMiscObjUpdate((CDAPMiscObjUpdate)packet);
                break;

            case FLPACKET_SERVER_OBJECTCARGOUPDATE:
                {
                    CDAPObjectCargoUpdate p = (CDAPObjectCargoUpdate)packet;
                    EquipDesc item = new();
                    item.set_id(p.id);
                    item.set_arch_id(p.archID);
                    item.set_count(p.count);
                    item.set_status(p.status);
                    item.make_internal();
                    item.set_equipped(false);
                    item.set_temporary(p.temporary != 0);
                    g_pClient!.Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(1, p.@object, item);
                }
                break;

            case FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE:
                {
                    CDAPRemoteObjectCargoUpdate p = (CDAPRemoteObjectCargoUpdate)packet;
                    EquipDescVector cargo = new();
                    GetEquipDescs(p.equipment, cargo);
                    g_pClient!.Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(1, p.ship, cargo);
                }
                break;

            case FLPACKET_SERVER_SCANNOTIFY:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SCANNOTIFY(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_LAUNCH:
                {
                    CDAPLaunch p = (CDAPLaunch)packet;
                    FLPACKET_LAUNCH info = new();
                    info.ship = p.ship;
                    info.dockObject = p.from;
                    info.dockIndex = p.dock;
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    g_pClient!.Send_FLPACKET_SERVER_LAUNCH(1, info);
                }
                break;

            case FLPACKET_SERVER_LAND:
                {
                    CDAPValueTripletPacket p = (CDAPValueTripletPacket)packet;
                    FLPACKET_LAND info = new();
                    info.ship = p.first;
                    info.dockObject = p.second;
                    info.@base = p.third;
                    g_pClient!.Send_FLPACKET_SERVER_LAND(1, info);
                }
                break;

            case FLPACKET_SERVER_SYSTEM_SWITCH_OUT:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    FLPACKET_SYSTEM_SWITCH_OUT info = switchOutInfo;
                    info.ship = p.first;
                    info.gate = p.second;
                    g_pClient!.Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(1, info);
                }
                break;

            case FLPACKET_SERVER_SYSTEM_SWITCH_IN:
                {
                    CDAPSystemSwitchIn p = (CDAPSystemSwitchIn)packet;
                    FLPACKET_SYSTEM_SWITCH_IN info = switchInInfo;
                    info.ship = p.ship;
                    info.gateType = p.gateType;
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
                    g_pClient!.Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(1, info);
                }
                break;

            case FLPACKET_SERVER_REQUESTCREATESHIPRESP:
                {
                    CDAPRequestCreateShipResp p = (CDAPRequestCreateShipResp)packet;
                    g_pClient!.Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(1, p.response, p.ship);
                }
                break;

            case FLPACKET_SERVER_SETSHIPARCH:
                g_pClient!.Send_FLPACKET_SERVER_SETSHIPARCH(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_SETEQUIPMENT:
                {
                    EquipDescVector equipment = new();
                    GetEquipDescs(((CDAPEquipListPacket)packet).equipment, equipment);
                    g_pClient!.Send_FLPACKET_SERVER_SETEQUIPMENT(1, equipment);
                }
                break;

            case FLPACKET_SERVER_SETADDITEM:
                {
                    CDAPSetAddItem p = (CDAPSetAddItem)packet;
                    EquipDesc item = new();
                    item.set_arch_id(p.archID);
                    item.set_id((ushort)p.id);
                    item.set_count((int)p.count);
                    item.set_status(p.status);
                    item.set_equipped(p.equipped);
                    item.set_temporary(p.temporary);
                    if (p.hardpointLength > 0)
                    {
                        item.set_hardpoint(CRuntime.FromAnsi(p.hardpoint));
                    }
                    else
                    {
                        item.make_internal();
                    }
                    g_pClient!.Send_FLPACKET_SERVER_SETADDITEM(1, p.combined, item);
                }
                break;

            case FLPACKET_SERVER_SETREMOVEITEM:
                {
                    CDAPValueTripletPacket p = (CDAPValueTripletPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SETREMOVEITEM(1, p.third, (ushort)p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_SETCASH:
                g_pClient!.Send_FLPACKET_SERVER_SETCASH(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_SETREPUTATION:
                HandleSetReputation((CDAPSetReputation)packet);
                break;

            case FLPACKET_SERVER_REQUESTSPACESCRIPT:
                HandleRequestSpaceScript((CDAPRequestSpaceScript)packet);
                break;

            case FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE:
                {
                    CDAPSetMissionObjectiveState p = (CDAPSetMissionObjectiveState)packet;
                    FLPACKET_SETMISSIONOBJECTIVESTATE info = new();
                    info.missionId = p.mission;
                    info.objective = (byte)p.index;
                    info.state = p.state;
                    g_pClient!.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(1, info);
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
                    info.type = p.kind;
                    g_pClient!.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(1, info);
                }
                break;

            case FLPACKET_SERVER_MISSIONSAVEA:
                g_pClient!.Send_FLPACKET_SERVER_MISSIONSAVEA(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_REQUEST_RETURNED:
                {
                    CDAPRequestReturned p = (CDAPRequestReturned)packet;
                    g_pClient!.Send_FLPACKET_SERVER_REQUEST_RETURNED(1, p.ship, p.requestType, p.response, p.param);
                }
                break;

            case FLPACKET_SERVER_SET_CAMERA:
                {
                    CDAPSetCamera p = (CDAPSetCamera)packet;
                    FLPACKET_SETCAMERA info = new();
                    info.position = new Vector(p.position.x, p.position.y, p.position.z);
                    info.orientation = new Quaternion(p.orientation.w, p.orientation.x, p.orientation.y, p.orientation.z);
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
                    g_pClient!.Send_FLPACKET_SERVER_SENDCOMM(1, p.sender, p.receiver, p.voice, p.costume, p.name, p.lines,
                        p.lineCount, p.kind, p.radioSilence, false);
                }
                break;

            case FLPACKET_SERVER_SENDNNMESSAGE:
                g_pClient!.Send_FLPACKET_SERVER_SENDNNMESSAGE(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_SET_MUSIC:
                {
                    CDAPSetMusic p = (CDAPSetMusic)packet;
                    g_pClient!.Send_FLPACKET_SERVER_SET_MUSIC(1, p.spaceMusic, p.dangerMusic, p.battleMusic, p.overrideMusic, p.playOnce, p.crossFadeDuration);
                }
                break;

            case FLPACKET_SERVER_CANCEL_MUSIC:
                g_pClient!.Send_FLPACKET_SERVER_CANCEL_MUSIC(1);
                break;

            case FLPACKET_SERVER_PLAY_SOUND_EFFECT:
                g_pClient!.Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_PLAYERLIST:
                {
                    CDAPPlayerList p = (CDAPPlayerList)packet;
                    switch (p.action)
                    {
                        case 1:
                            {
                                string? name = p.name == null ? null : Text.FromWide(p.name);
                                g_pClient!.Send_FLPACKET_SERVER_PLAYERLIST(1, name, p.player, (sbyte)(p.quiet != 0 ? 1 : 0));
                            }
                            break;

                        case 2:
                            g_pClient!.PlayerIsLeavingServer(1, p.player);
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
                g_pClient!.Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(1, ((CDAPGFMissionVendorWhyEmpty)packet).reason);
                break;

            case FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST:
                g_pClient!.Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(1, ((CDAPValuePacket)packet).value);
                break;

            case FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYNEWSBROADCAST:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(1, p.first, p.second);
                }
                break;

            case FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT:
                {
                    CDAPValuePairPacket p = (CDAPValuePairPacket)packet;
                    g_pClient!.Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(1, p.first, p.second);
                }
                break;
        }
    }
}

internal static partial class FLClientPacketHandler_cpp
{
    internal static void HandleCharacterInfo(CDAPCharacterInfo packet)
    {
        FLPACKET_CHARACTERINFO info = new();
        foreach (CDAPCharacterInfo.Character? source in packet.characters)
        {
            if (source == null)
            {
                continue;
            }

            CCharacterSet.CharacterInfo character = new CCharacterSet.CharacterInfo();
            character.id = source.id;
            character.isRestart = source.isNewGame != 0;
            character.isAutoSave = source.isAutoSave != 0;
            character.inUse = source.inUse != 0;
            character.name = source.name;
            character.description = source.description;
            character.descriptionIds = source.descriptionStrID;
            character.fileTimeLow = source.timeLow;
            character.fileTimeHigh = source.timeHigh;
            character.shipArch = source.ship;
            character.money = source.money;
            character.hullStatus = source.hullStatus;
            character.system = source.system;
            character.@base = source.@base;
            character.room = source.room;
            character.voice = source.voice;
            character.rank = source.rank;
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
                desc.set_temporary(item.temporary);
                desc.set_hardpoint(CRuntime.FromAnsi(item.hardpoint));
                character.equipment.equip.push_back(desc);
            }
            character.collisionGroups.CopyFrom(source.collisionGroups);

            info.characters.append(character);
        }
        info.failedSaves = packet.failedSaves;

        g_pClient!.Send_FLPACKET_SERVER_CHARACTERINFO(1, info);
    }

    internal static void HandleDamageObject(CDAPDamageSpaceObj packet)
    {
        DamageList damage = new();
        packet.GetDamage(damage);
        g_pClient!.Send_FLPACKET_SERVER_DAMAGEOBJECT(1, packet.@object, damage);
    }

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
        info.@base = packet.@base;
        info.vibe = packet.rep;
        GetCostume(ref info.costume, packet.costume);
        info.voiceID = packet.voiceID;
        info.hitPts = packet.hitPoints;
        info.loadout = packet.loadout;
        info.pos = new Vector(packet.pos.x, packet.pos.y, packet.pos.z);
        info.orientation = new Quaternion(packet.dir.w, packet.dir.x, packet.dir.y, packet.dir.z);
        foreach (PacketEquipItem? item in packet.equipment.GetItems())
        {
            EquipDesc desc = new();
            GetEquipDesc(desc, item!);
            info.equipment.equip.push_back(desc);
        }
        info.collisionGroups.CopyFrom(packet.groups);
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
        switch (p!.kind)
        {
            case PLAYERTRADE_INITIATE:
                g_pClient!.PlayerInitiateTrade(1, p.target);
                break;

            case PLAYERTRADE_TERMINATE:
                g_pClient!.PlayerTradeTarget(1, p.reason);
                break;

            case PLAYERTRADE_ACCEPT:
                g_pClient!.PlayerAcceptTrade(1, p.target, p.accept);
                break;

            case PLAYERTRADE_SET_MONEY:
                g_pClient!.PlayerSetTradeMoney(1, p.target, p.money);
                break;

            case PLAYERTRADE_ADD_EQUIP:
                {
                    EquipDesc item = new();
                    item.set_arch_id(p.archID);
                    item.set_count((int)p.count);
                    item.set_status(p.status);
                    item.set_id(p.id);
                    g_pClient!.PlayerAddTradeEquip(1, p.target, item);
                }
                break;

            case PLAYERTRADE_DEL_EQUIP:
                {
                    EquipDesc item = new();
                    item.set_arch_id(p.archID);
                    item.set_count((int)p.count);
                    item.set_id(p.id);
                    g_pClient!.PlayerRemoveTradeEquip(1, p.target, item);
                }
                break;

            case PLAYERTRADE_REQUEST:
                g_pClient!.PlayerRequestTrade(1, p.target);
                break;

            case PLAYERTRADE_STOP_REQUEST:
                g_pClient!.PlayerStopTradeRequest(1, p.target);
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
            items[@out].id = item.id;
            items[@out].contentsArchID = item.contentsArchID;
            items[@out].contentsHitPts = item.contentsHitPts;
            items[@out].units = item.units;
            items[@out].archID = item.archID;
            items[@out].hitPts = item.hitPts;
            items[@out].name = item.name;
            items[@out].position = new Vector(item.position.x, item.position.y, item.position.z);
            items[@out].velocity = new Vector(item.velocity.x, item.velocity.y, item.velocity.z);
            items[@out].orientation = new Quaternion(item.orientation.w, item.orientation.x, item.orientation.y, item.orientation.z);
            items[@out].flagged = item.flagged;
            items[@out].temporary = item.temporary;
            ++@out;
        }

        FLPACKET_CREATELOOT info = new();
        info.ownerID = p.ownerID;
        info.kind = p.reason;
        info.count = (byte)items.Length;
        info.items = items;
        g_pClient!.Send_FLPACKET_SERVER_CREATELOOT(1, info);
    }

    internal static void HandleSetReputation(CDAPSetReputation? p)
    {
        FLPACKET_SETREPUTATION info = new();
        info.vibe = (int)p!.target;
        info.attitude = p.attitude;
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

    internal static void HandleSetMissionObjectives(CDAPSetMissionObjectives? p)
    {
        FLPACKET_SETMISSIONOBJECTIVES info = new();
        info.missionId = p!.mission;
        info.title.CopyFrom(p.title);
        info.text.CopyFrom(p.text);
        info.missionType = (byte)p.missionType;

        FLPACKET_MISSIONOBJECTIVE[] objectives = Arrays.New<FLPACKET_MISSIONOBJECTIVE>(p.objectives.size());
        int @out = 0;
        foreach (CDAPSetMissionObjectives.Objective? objective in p.objectives)
        {
            objectives[@out].state = objective!.state;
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
        info.@object = p!.@object;
        info.position = p.offset;
        info.kind = p.withoutOffset ? 1 : 2;
        if (p.script != null)
        {
            info.script = CRuntime.FromAnsi(p.script);
        }
        g_pClient!.Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(1, info);
    }

    internal static void HandleMiscObjUpdate(CDAPMiscObjUpdate? p)
    {
        if ((p!.flags & MISCOBJ_AFFILIATION) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_SHIP_AFFILIATION(1, p.ship, p.affiliation);
        }
        if ((p.flags & MISCOBJ_GROUP) != 0)
        {
            if ((p.flags & MISCOBJ_PLAYER) != 0)
            {
                g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_GROUP(1, p.player, p.group);
            }
            else
            {
                g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_SHIP_GROUP(1, p.ship, p.group);
            }
        }
        if ((p.flags & MISCOBJ_MISSION) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_GROUP_MISSION(1, p.mission, p.setBy);
        }
        if ((p.flags & MISCOBJ_MOTD) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_MOTD(1, p.motd);
        }
        if ((p.flags & MISCOBJ_RANK) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_RANK(1, p.player, p.rank);
        }
        if ((p.flags & MISCOBJ_SYSTEM) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_SYSTEM(1, p.player, p.system);
        }
        if ((p.flags & MISCOBJ_FORMATION) != 0)
        {
            g_pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_FORMATION(1, p.formation);
        }
    }
}
