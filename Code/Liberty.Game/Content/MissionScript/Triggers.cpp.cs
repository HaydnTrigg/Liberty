
namespace Liberty.Game.Content;
using System;
using System.IO;
using System.Collections.Immutable;
using static Liberty.Game.Content.Triggers_cpp;

public partial class MissionTrigger
{
    public void read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            bool known = false;

            foreach (ConditionType type in CONDITION_TYPES)
            {
                if (ini.is_value(type.name))
                {
                    condition?.Delete();
                    events.Clear();
                    condition = type.create!(mission);
                    condition!.read(ini);
                    foreach (int @event in type.events)
                    {
                        if (@event != 0)
                        {
                            events.Add(@event);
                        }
                    }
                    known = true;
                    break;
                }
            }
            if (known)
            {
                continue;
            }

            foreach (ActionType type in ACTION_TYPES)
            {
                if (ini.is_value(type.name))
                {
                    TriggerAction? action = type.create!(mission);

                    action!.read(ini);
                    actions.Add(action);
                    action.set_trigger(id);
                    known = true;
                    break;
                }
            }
            if (known)
            {
                continue;
            }

            if (ini.is_value("InitState"))
            {
                string? value = ini.get_value_string(0);

                if (string.Equals("ACTIVE", value, StringComparison.OrdinalIgnoreCase))
                {
                    state = ACTIVE;
                }
                else if (string.Equals("INACTIVE", value, StringComparison.OrdinalIgnoreCase))
                {
                    state = INACTIVE;
                }
                else if (string.Equals("COMPLETE", value, StringComparison.OrdinalIgnoreCase))
                {
                    state = COMPLETE;
                }
            }
            else if (ini.is_value("repeatable"))
            {
                if (ini.get_value_bool(0))
                {
                    repeatable = true;
                }
            }
        }
    }

    public void fire(int @event, object? data)
    {
        if (state == ACTIVE && condition!.test(@event, data))
        {
            state = COMPLETE;
            foreach (TriggerAction? action in actions)
            {
                action!.execute();
            }

            if (repeatable)
            {
                activate();
            }
        }
    }

    public void save(TextWriter? file)
    {
        condition!.save(file);
    }

    public void delete_parts()
    {
        condition?.Delete();

        foreach (TriggerAction? action in actions)
        {
            action?.Delete();
        }
    }

    public void activate()
    {
        state = ACTIVE;
        if (condition != null)
        {
            condition.activate();
        }
    }
}

internal static partial class Triggers_cpp
{

    public sealed partial class ConditionType
    {
        public string? name { get; init; }
        public global::System.Func<MissionBase?, TriggerCondition?>? create { get; init; }
        public ImmutableArray<int> events { get; init; }
    }

    public sealed partial class ActionType
    {
        public string? name { get; init; }
        public global::System.Func<MissionBase?, TriggerAction?>? create { get; init; }
    }

    internal static readonly ImmutableArray<ConditionType> CONDITION_TYPES =
    [
        new() { name = "Cnd_BaseEnter", create = static mission => new Cnd_BaseEnter(mission), events = [(int)CONTROLLER_MSG_BASE_ENTER, 0, 0] },
        new() { name = "Cnd_BaseExit", create = static mission => new Cnd_BaseExit(mission), events = [(int)CONTROLLER_MSG_BASE_EXIT, 0, 0] },
        new() { name = "Cnd_CargoScanned", create = static mission => new Cnd_CargoScanned(mission), events = [(int)CONTROLLER_MSG_SCAN_CARGO, 0, 0] },
        new() { name = "Cnd_CharSelect", create = static mission => new Cnd_CharSelect(mission), events = [(int)CONTROLLER_MSG_GF_OBJ_SELECTED, 0, 0] },
        new() { name = "Cnd_CommComplete", create = static mission => new Cnd_CommComplete(mission), events = [(int)CONTROLLER_MSG_COMM_COMPLETE, 0, 0] },
        new() { name = "Cnd_CmpToPlane", create = static mission => new Cnd_CmpToPlane(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_Destroyed", create = static mission => new Cnd_Destroyed(mission), events = [(int)CONTROLLER_MSG_OBJECT_DESTROYED, 0, 0] },
        new() { name = "Cnd_DistCircle", create = static mission => new Cnd_DistCircle(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_DistShip", create = static mission => new Cnd_DistShip(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_DistVec", create = static mission => new Cnd_DistVec(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_DistVecLbl", create = static mission => new Cnd_DistVecLbl(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_EncLaunched", create = static mission => new Cnd_EncLaunched(mission), events = [CONTENT_MSG_ENCOUNTER_LAUNCHED, 0, 0] },
        new() { name = "Cnd_HasMsn", create = static mission => new Cnd_HasMsn(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_HealthDec", create = static mission => new Cnd_HealthDec(mission), events = [(int)CONTROLLER_MSG_DAMAGE, 0, 0] },
        new() { name = "Cnd_InSpace", create = static mission => new Cnd_InSpace(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_InTradelane", create = static mission => new Cnd_InTradelane(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_InZone", create = static mission => new Cnd_InZone(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_JumpgateAct", create = static mission => new Cnd_JumpgateAct(mission), events = [CONTENT_MSG_JUMPGATE_ACTIVATED, 0, 0] },
        new() { name = "Cnd_JumpInComplete", create = static mission => new Cnd_JumpInComplete(mission), events = [(int)CONTROLLER_MSG_JUMP_IN_COMPLETE, 0, 0] },
        new() { name = "Cnd_LaunchComplete", create = static mission => new Cnd_LaunchComplete(mission), events = [(int)CONTROLLER_MSG_LAUNCH_COMPLETE, 0, 0] },
        new() { name = "Cnd_LocEnter", create = static mission => new Cnd_LocEnter(mission), events = [(int)CONTROLLER_MSG_LOCATION_ENTER, 0, 0] },
        new() { name = "Cnd_LocExit", create = static mission => new Cnd_LocExit(mission), events = [(int)CONTROLLER_MSG_LOCATION_EXIT, 0, 0] },
        new() { name = "Cnd_LootAcquired", create = static mission => new Cnd_LootAcquired(mission), events = [(int)CONTROLLER_MSG_TRACTORED, 0, 0] },
        new() { name = "Cnd_MsnResponse", create = static mission => new Cnd_MsnResponse(mission), events = [(int)CONTROLLER_MSG_MISSION_RESPONSE, 0, 0] },
        new() { name = "Cnd_NPCSystemEnter", create = static mission => new Cnd_NPCSystemEnter(mission), events = [CONTENT_MSG_SHIP_SYSTEM_ENTER, (int)CONTROLLER_MSG_HEARTBEAT, CONTENT_MSG_NPC_CREATED] },
        new() { name = "Cnd_NPCSystemExit", create = static mission => new Cnd_NPCSystemExit(mission), events = [CONTENT_MSG_NPC_SYSTEM_EXIT, 0, 0] },
        new() { name = "Cnd_PlayerLaunch", create = static mission => new Cnd_PlayerLaunch(mission), events = [(int)CONTROLLER_MSG_PLAYER_LAUNCH, 0, 0] },
        new() { name = "Cnd_PlayerManeuver", create = static mission => new Cnd_PlayerManeuver(mission), events = [(int)CONTROLLER_MSG_MANEUVER, 0, 0] },
        new() { name = "Cnd_PopUpDialog", create = static mission => new Cnd_PopUpDialog(mission), events = [(int)CONTROLLER_MSG_POPUP_DIALOG, 0, 0] },
        new() { name = "Cnd_ProjHit", create = static mission => new Cnd_ProjHit(mission), events = [(int)CONTROLLER_MSG_DAMAGE, 0, 0] },
        new() { name = "Cnd_ProjHitShipToLbl", create = static mission => new Cnd_ProjHitShipToLbl(mission), events = [(int)CONTROLLER_MSG_DAMAGE, 0, 0] },
        new() { name = "Cnd_RTCDone", create = static mission => new Cnd_RTCDone(mission), events = [(int)CONTROLLER_MSG_RTC_DONE, 0, 0] },
        new() { name = "Cnd_RumorHeard", create = static mission => new Cnd_RumorHeard(mission), events = [CONTENT_MSG_RUMOR_HEARD, 0, 0] },
        new() { name = "Cnd_SpaceEnter", create = static mission => new Cnd_SpaceEnter(mission), events = [(int)CONTROLLER_MSG_PLAYER_LAUNCHED, 0, 0] },
        new() { name = "Cnd_SpaceExit", create = static mission => new Cnd_SpaceExit(mission), events = [(int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED, 0, 0] },
        new() { name = "Cnd_SystemEnter", create = static mission => new Cnd_SystemEnter(mission), events = [(int)CONTROLLER_MSG_SYSTEM_ENTER, 0, 0] },
        new() { name = "Cnd_SystemExit", create = static mission => new Cnd_SystemExit(mission), events = [(int)CONTROLLER_MSG_SYSTEM_EXIT, 0, 0] },
        new() { name = "Cnd_TetherBroke", create = static mission => new Cnd_TetherBroke(mission), events = [CONTENT_MSG_SHIP_TETHER, 0, 0] },
        new() { name = "Cnd_Timer", create = static mission => new Cnd_Timer(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_TLEntered", create = static mission => new Cnd_TLEntered(mission), events = [(int)CONTROLLER_MSG_TRADELANE_ENTER, 0, 0] },
        new() { name = "Cnd_TLExited", create = static mission => new Cnd_TLExited(mission), events = [(int)CONTROLLER_MSG_TRADELANE_LEAVE, 0, 0] },
        new() { name = "Cnd_True", create = static mission => new Cnd_True(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_WatchTrigger", create = static mission => new Cnd_WatchTrigger(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
        new() { name = "Cnd_WatchVibe", create = static mission => new Cnd_WatchVibe(mission), events = [(int)CONTROLLER_MSG_HEARTBEAT, 0, 0] },
    ];

    internal static readonly ImmutableArray<ActionType> ACTION_TYPES =
    [
        new() { name = "Act_ActTrig", create = static mission => new Act_ActTrig(mission) },
        new() { name = "Act_AddAmbient", create = static mission => new Act_AddAmbient(mission) },
        new() { name = "Act_AddRTC", create = static mission => new Act_AddRTC(mission) },
        new() { name = "Act_AdjAcct", create = static mission => new Act_AdjAcct(mission) },
        new() { name = "Act_AdjHealth", create = static mission => new Act_AdjHealth(mission) },
        new() { name = "Act_CallThorn", create = static mission => new Act_CallThorn(mission) },
        new() { name = "Act_ChangeState", create = static mission => new Act_ChangeState(mission) },
        new() { name = "Act_Cloak", create = static mission => new Act_Cloak(mission) },
        new() { name = "Act_DeactTrig", create = static mission => new Act_DeactTrig(mission) },
        new() { name = "Act_DebugMsg", create = static mission => new Act_DebugMsg(mission) },
        new() { name = "Act_Destroy", create = static mission => new Act_Destroy(mission) },
        new() { name = "Act_DisableEnc", create = static mission => new Act_DisableEnc(mission) },
        new() { name = "Act_DisableFriendlyFire", create = static mission => new Act_DisableFriendlyFire(mission) },
        new() { name = "Act_DisableTradelane", create = static mission => new Act_DisableTradelane(mission) },
        new() { name = "Act_DockRequest", create = static mission => new Act_DockRequest(mission) },
        new() { name = "Act_EnableEnc", create = static mission => new Act_EnableEnc(mission) },
        new() { name = "Act_EnableManeuver", create = static mission => new Act_EnableManeuver(mission) },
        new() { name = "Act_EtherComm", create = static mission => new Act_EtherComm(mission) },
        new() { name = "Act_ForceLand", create = static mission => new Act_ForceLand(mission) },
        new() { name = "Act_GCSClamp", create = static mission => new Act_GCSClamp(mission) },
        new() { name = "Act_GiveMB", create = static mission => new Act_GiveMB(mission) },
        new() { name = "Act_GiveNNObjs", create = static mission => new Act_GiveNNObjs(mission) },
        new() { name = "Act_GiveObjList", create = static mission => new Act_GiveObjList(mission) },
        new() { name = "Act_HostileClamp", create = static mission => new Act_HostileClamp(mission) },
        new() { name = "Act_Invulnerable", create = static mission => new Act_Invulnerable(mission) },
        new() { name = "Act_Jumper", create = static mission => new Act_Jumper(mission) },
        new() { name = "Act_LightFuse", create = static mission => new Act_LightFuse(mission) },
        new() { name = "Act_LockDock", create = static mission => new Act_LockDock(mission) },
        new() { name = "Act_LockManeuvers", create = static mission => new Act_LockManeuvers(mission) },
        new() { name = "Act_MarkObj", create = static mission => new Act_MarkObj(mission) },
        new() { name = "Act_MovePlayer", create = static mission => new Act_MovePlayer(mission) },
        new() { name = "Act_NagClamp", create = static mission => new Act_NagClamp(mission) },
        new() { name = "Act_NagDistLeaving", create = static mission => new Act_NagDistLeaving(mission) },
        new() { name = "Act_NagDistTowards", create = static mission => new Act_NagDistTowards(mission) },
        new() { name = "Act_NagGreet", create = static mission => new Act_NagGreet(mission) },
        new() { name = "Act_NagOff", create = static mission => new Act_NagOff(mission) },
        new() { name = "Act_NNPath", create = static mission => new Act_NNPath(mission) },
        new() { name = "Act_NNIds", create = static mission => new Act_NNIds(mission) },
        new() { name = "Act_PlayerCanDock", create = static mission => new Act_PlayerCanDock(mission) },
        new() { name = "Act_PlayerCanTradelane", create = static mission => new Act_PlayerCanTradelane(mission) },
        new() { name = "Act_PlayerEnemyClamp", create = static mission => new Act_PlayerEnemyClamp(mission) },
        new() { name = "Act_PlayerForm", create = static mission => new Act_PlayerForm(mission) },
        new() { name = "Act_PlayMusic", create = static mission => new Act_PlayMusic(mission) },
        new() { name = "Act_PlayNN", create = static mission => new Act_PlayNN(mission) },
        new() { name = "Act_PlaySoundEffect", create = static mission => new Act_PlaySoundEffect(mission) },
        new() { name = "Act_PilotParams", create = static mission => new Act_PilotParams(mission) },
        new() { name = "Act_PobjIdle", create = static mission => new Act_PobjIdle(mission) },
        new() { name = "Act_PopUpDialog", create = static mission => new Act_PopUpDialog(mission) },
        new() { name = "Act_SetPriority", create = static mission => new Act_SetPriority(mission) },
        new() { name = "Act_RandomPop", create = static mission => new Act_RandomPop(mission) },
        new() { name = "Act_RandomPopSphere", create = static mission => new Act_RandomPopSphere(mission) },
        new() { name = "Act_RelocateForm", create = static mission => new Act_RelocateForm(mission) },
        new() { name = "Act_RelocateShip", create = static mission => new Act_RelocateShip(mission) },
        new() { name = "Act_RemoveAmbient", create = static mission => new Act_RemoveAmbient(mission) },
        new() { name = "Act_RemoveCargo", create = static mission => new Act_RemoveCargo(mission) },
        new() { name = "Act_RemoveRTC", create = static mission => new Act_RemoveRTC(mission) },
        new() { name = "Act_RepChangeRequest", create = static mission => new Act_RepChangeRequest(mission) },
        new() { name = "Act_RevertCam", create = static mission => new Act_RevertCam(mission) },
        new() { name = "Act_RpopAttClamp", create = static mission => new Act_RpopAttClamp(mission) },
        new() { name = "Act_RpopTLAttacksEnabled", create = static mission => new Act_RpopTLAttacksEnabled(mission) },
        new() { name = "Act_Save", create = static mission => new Act_Save(mission) },
        new() { name = "Act_SendComm", create = static mission => new Act_SendComm(mission) },
        new() { name = "Act_SetFlee", create = static mission => new Act_SetFlee(mission) },
        new() { name = "Act_SetInitialPlayerPos", create = static mission => new Act_SetInitialPlayerPos(mission) },
        new() { name = "Act_SetLifeTime", create = static mission => new Act_SetLifeTime(mission) },
        new() { name = "Act_SetNNHidden", create = static mission => new Act_SetNNHidden(mission) },
        new() { name = "Act_SetNNObj", create = static mission => new Act_SetNNObj(mission) },
        new() { name = "Act_SetNNState", create = static mission => new Act_SetNNState(mission) },
        new() { name = "Act_SetOffer", create = static mission => new Act_SetOffer(mission) },
        new() { name = "Act_SetOrient", create = static mission => new Act_SetOrient(mission) },
        new() { name = "Act_SetRep", create = static mission => new Act_SetRep(mission) },
        new() { name = "Act_SetShipAndLoadout", create = static mission => new Act_SetShipAndLoadout(mission) },
        new() { name = "Act_SetTitle", create = static mission => new Act_SetTitle(mission) },
        new() { name = "Act_SetVibe", create = static mission => new Act_SetVibe(mission) },
        new() { name = "Act_SetVibeLbl", create = static mission => new Act_SetVibeLbl(mission) },
        new() { name = "Act_SetVibeLblToShip", create = static mission => new Act_SetVibeLblToShip(mission) },
        new() { name = "Act_SetVibeShipToLbl", create = static mission => new Act_SetVibeShipToLbl(mission) },
        new() { name = "Act_SetVibeOfferBaseHack", create = static mission => new Act_SetVibeOfferBaseHack(mission) },
        new() { name = "Act_SpawnFormation", create = static mission => new Act_SpawnFormation(mission) },
        new() { name = "Act_SpawnLoot", create = static mission => new Act_SpawnLoot(mission) },
        new() { name = "Act_SpawnShip", create = static mission => new Act_SpawnShip(mission) },
        new() { name = "Act_SpawnShipRel", create = static mission => new Act_SpawnShipRel(mission) },
        new() { name = "Act_SpawnSolar", create = static mission => new Act_SpawnSolar(mission) },
        new() { name = "Act_StartDialog", create = static mission => new Act_StartDialog(mission) },
        new() { name = "Act_StaticCam", create = static mission => new Act_StaticCam(mission) },
    ];
}
