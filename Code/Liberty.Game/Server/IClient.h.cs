
namespace Liberty.Game.Server;

public abstract partial class IClient
{
    public abstract void Send_FLPACKET_COMMON_FIREWEAPON(uint client, XFireWeaponInfo info);

    public abstract void Send_FLPACKET_COMMON_ACTIVATEEQUIP(uint client, XActivateEquip info);

    public abstract void Send_FLPACKET_COMMON_ACTIVATECRUISE(uint client, XActivateCruise info);

    public abstract void Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(uint client, XActivateThrusters info);

    public abstract void Send_FLPACKET_COMMON_SETTARGET(uint client, XSetTarget info);

    public abstract void Send_FLPACKET_COMMON_TRACTOROBJECTS(uint client, XTractorObjects info);

    public abstract void Send_FLPACKET_COMMON_GOTRADELANE(uint client, XGoTradelane info);

    public abstract void Send_FLPACKET_COMMON_STOPTRADELANE(uint client, uint ship, uint ring1, uint ring2);

    public abstract void Send_FLPACKET_COMMON_JETTISONCARGO(uint client, XJettisonCargo info);

    public abstract void SendPacket(uint client, CDAPacket? packet);

    public abstract bool Startup(uint arg0, uint arg1);

    public abstract void nullsub(uint arg0);

    public abstract void Send_FLPACKET_SERVER_LOGINRESPONSE(uint client, FLPACKET_LOGINRESPONSE info);

    public abstract void Send_FLPACKET_SERVER_CHARACTERINFO(uint client, FLPACKET_CHARACTERINFO info);

    public abstract void Send_FLPACKET_SERVER_CHARSELECTVERIFIED(uint client, FLPACKET_CHARSELECTVERIFIED info);

    public abstract void Shutdown();

    public abstract int DispatchMsgs();

    public abstract bool CDPClientProxy__Disconnect(uint client);

    public abstract uint CDPClientProxy__GetSendQSize(uint client);

    public abstract uint CDPClientProxy__GetSendQBytes(uint client);

    public abstract double CDPClientProxy__GetLinkSaturation(uint client);

    public abstract void Send_FLPACKET_SERVER_SETSHIPARCH(uint client, uint arch_id);

    public abstract void Send_FLPACKET_SERVER_SETHULLSTATUS(uint client, float status);

    public abstract void Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(uint client, StdList<CollisionGroupDesc> groups);

    public abstract void Send_FLPACKET_SERVER_SETEQUIPMENT(uint client, EquipDescVector equipment);

    public abstract void Send_FLPACKET_SERVER_SETCARGO(uint client, EquipDescVector cargo);

    public abstract void Send_FLPACKET_SERVER_SETADDITEM(uint client, uint combined, EquipDesc item);

    public abstract void Send_FLPACKET_SERVER_SETREMOVEITEM(uint client, uint result, ushort id, uint count);

    public abstract void Send_FLPACKET_SERVER_SETSTARTROOM(uint client, uint @base, uint room);

    public abstract void Send_FLPACKET_SERVER_GFDESTROYCHARACTER(uint client, uint room, uint id);

    public abstract void Send_FLPACKET_SERVER_GFUPDATECHAR(uint client, CharacterProperties character);

    public abstract void Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(uint client, uint room);

    public abstract void Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(uint client, ScriptBehavior behavior);

    public abstract void Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(uint client, uint room, uint id);

    public abstract void Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(uint client, uint room);

    public abstract void Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(uint client, AmbientScriptProperties script);

    public abstract void Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(uint client, uint room, uint id);

    public abstract void Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(uint client, uint room);

    public abstract void Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(uint client, uint @base, uint id);

    public abstract void Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(uint client, MissionVendorProperties mission);

    public abstract void Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(uint client, uint @base);

    public abstract void Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(uint client, MissionVendorAcceptance acceptance);

    public abstract void Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(uint client, uint reason);

    public abstract void Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(uint client, uint @base, uint id);

    public abstract void Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(uint client, NewsBroadcastProperties news);

    public abstract void Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(uint client, uint @base);

    public abstract void Send_FLPACKET_SERVER_CREATESOLAR(uint client, CSolarCreateInfo info);

    public abstract void Send_FLPACKET_SERVER_CREATESHIP(uint client, CShipCreateInfo info);

    public abstract void Send_FLPACKET_SERVER_CREATELOOT(uint client, FLPACKET_CREATELOOT info);

    public abstract void Send_FLPACKET_SERVER_CREATEMINE(uint client, FLPACKET_CREATEMINE info);

    public abstract void Send_FLPACKET_SERVER_CREATEGUIDED(uint client, FLPACKET_CREATEGUIDED info);

    public abstract void Send_FLPACKET_SERVER_CREATECOUNTER(uint client, FLPACKET_CREATEMINE info);

    public abstract void Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(uint client, FLPACKET_EXPLODEASTEROIDMINE info);

    public abstract void Send_FLPACKET_SERVER_SETGUIDEDTARGET(uint client, uint arg1, uint arg2, ushort arg3);

    public abstract void Send_FLPACKET_COMMON_UPDATEOBJECT(uint client, SSPObjUpdateInfoSimple info);

    public abstract void Send_FLPACKET_SERVER_DESTROYOBJECT(uint client, FLPACKET_DESTROYOBJECT info);

    public abstract void Send_FLPACKET_SERVER_ACTIVATEOBJECT(uint client, FLPACKET_ACTIVATEOBJECT info);

    public abstract void Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(uint client, FLPACKET_SYSTEM_SWITCH_OUT info);

    public abstract void Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(uint client, FLPACKET_SYSTEM_SWITCH_IN info);

    public abstract void Send_FLPACKET_SERVER_LAND(uint client, FLPACKET_LAND info);

    public abstract void Send_FLPACKET_SERVER_LAUNCH(uint client, FLPACKET_LAUNCH info);

    public abstract void Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(uint client, bool response, uint ship);

    public abstract void Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(uint client, FLPACKET_REQUESTSPACESCRIPT info);

    public abstract void Send_FLPACKET_SERVER_DAMAGEOBJECT(uint client, uint @object, DamageList damage);

    public abstract void Send_FLPACKET_SERVER_ITEMTRACTORED(uint client, FLPACKET_ITEMTRACTORED info);

    public abstract void Send_FLPACKET_SERVER_USE_ITEM(uint client, FLPACKET_USEITEM info);

    public abstract void Send_FLPACKET_SERVER_SETREPUTATION(uint client, FLPACKET_SETREPUTATION info);

    public abstract void Send_FLPACKET_SERVER_ADJUSTATTITUDE(uint client, FLPACKET_ADJUSTATTITUDE info);

    public abstract void Send_FLPACKET_SERVER_SENDCOMM(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int line_count, uint type, float radio_silence, bool global);

    public abstract void Send_FLPACKET_SERVER_SENDNNMESSAGE(uint client, uint message);

    public abstract void Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(uint client, FLPACKET_SETMISSIONMESSAGE info);

    public abstract void Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(uint client, FLPACKET_REPLACEMISSIONOBJECTIVE info);

    public abstract void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(uint client, FLPACKET_SETMISSIONOBJECTIVES info);

    public abstract void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(uint client, FLPACKET_SETMISSIONOBJECTIVESTATE info);

    public abstract void Send_FLPACKET_SERVER_MISSIONSAVEA(uint client, uint strid);

    public abstract void Send_FLPACKET_SERVER_MARKOBJ(uint client, uint @object, uint mark);

    public abstract void Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(uint client, FLPACKET_CFGINTERFACENOTIFICATION info);

    public abstract void Send_FLPACKET_SERVER_SETCASH(uint client, uint cash);

    public abstract void Send_FLPACKET_SERVER_SETNUMKILLS(uint client, uint kills);

    public abstract void Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(uint client, uint successes);

    public abstract void Send_FLPACKET_SERVER_SETMISSIONFAILURES(uint client, uint failures);

    public abstract void Send_FLPACKET_SERVER_LOADHINT(uint client, CostumeHint hint);

    public abstract void Send_FLPACKET_SERVER_SETGROUPFEELINGS(uint client, FLPACKET_SETGROUPFEELINGS info);

    public abstract void Send_FLPACKET_SERVER_REQUEST_RETURNED(uint client, uint ship, uint type, int response, int param);

    public abstract void Send_FLPACKET_SERVER_REPAIROBJECT(uint client, FLPACKET_REPAIROBJECT info);

    public abstract void Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(uint client, uint ship_id, EquipDescVector cargo, byte arg3);

    public abstract void Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(uint client, uint @object, EquipDesc item);

    public abstract void Send_FLPACKET_SERVER_BURNFUSE(uint client, FLPACKET_BURNFUSE info);

    public abstract void Send_FLPACKET_SERVER_SET_CAMERA(uint client, FLPACKET_SETCAMERA info);

    public abstract void Send_FLPACKET_SERVER_REVERT_CAMERA(uint client);

    public abstract void Send_FLPACKET_SERVER_SET_STORY_CUE(uint client, uint cue);

    public abstract void Send_FLPACKET_COMMON_SET_WEAPON_GROUP(uint client, string groups);

    public abstract void Send_FLPACKET_COMMON_SET_VISITED_STATE(uint client, StdVector<VisitEntry> visits);

    public abstract void Send_FLPACKET_COMMON_REQUEST_BEST_PATH(uint client, BestPath path);

    public abstract void Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(uint client, PlayerStats stats);

    public abstract void Send_FLPACKET_COMMON_POP_UP_DIALOG(uint client, FmtStr title, FmtStr text, uint buttons);

    public abstract void Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(uint client, StdVector<GroupPosition> positions);

    public abstract void Send_FLPACKET_COMMON_SET_MISSION_LOG(uint client, MissionLogData log);

    public abstract void Send_FLPACKET_COMMON_SET_INTERFACE_STATE(uint client, int state);

    public abstract void Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(uint client, int level);

    public abstract void Send_FLPACKET_SERVER_SETDIRECTIVE(uint client, ref FLPACKET_SETDIRECTIVE info);

    public abstract void PlayerInitiateTrade(uint client, uint target);

    public abstract void PlayerTradeTarget(uint client, uint accepted);

    public abstract void PlayerAcceptTrade(uint client, uint target, bool accept);

    public abstract void PlayerSetTradeMoney(uint client, uint target, uint money);

    public abstract void PlayerAddTradeEquip(uint client, uint target, EquipDesc item);

    public abstract void PlayerRemoveTradeEquip(uint client, uint target, EquipDesc item);

    public abstract void PlayerRequestTrade(uint client, uint target);

    public abstract void PlayerStopTradeRequest(uint client, uint target);

    public abstract void Send_FLPACKET_SERVER_SCANNOTIFY(uint client, uint scanner, uint good);

    public abstract void Send_FLPACKET_SERVER_PLAYERLIST(uint client, string? name, uint player, sbyte quiet);

    public abstract void PlayerIsLeavingServer(uint client, uint player);

    public abstract void Send_FLPACKET_SERVER_PLAYERLIST_2(uint client);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_6(uint client, uint ship_id, uint group_id);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_7(uint client, uint mission, uint set_by);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE(uint client, string text);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_2(uint client, uint ship_id, uint affiliation);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_3(uint client, uint player, uint rank);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_4(uint client, uint player, uint group_id);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_5(uint client, uint player, uint system);

    public abstract void Send_FLPACKET_SERVER_MISCOBJUPDATE_8(uint client, StdVector<uint> list);

    public abstract void Send_FLPACKET_SERVER_FORMATION_UPDATE(uint client, uint ship, ref Vector offset);

    public abstract void Send_FLPACKET_SERVER_SET_MUSIC(uint client, uint space_music, uint danger_music, uint battle_music, uint override_music, bool play_once, float cross_fade_duration);

    public abstract void Send_FLPACKET_SERVER_CANCEL_MUSIC(uint client);

    public abstract void Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(uint client, uint sound);

    public abstract void DumpPacketStats(string? file_name);
}

public partial interface IChatClient
{
    void DispatchChat(CHAT_ID to, CHAT_ID from, uint size, object? rdl);
}

public delegate IClient? GetClientInterfaceProc();

public delegate IChatClient? GetChatClientInterfaceProc();

public static partial class Globals
{
    public const string GAME_CLIENT_MODULE = "Lancer.Native.dll";
}
