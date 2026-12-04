#include <string.h>

#include <list>
#include <vector>

#include <Common/INI_Reader.h>
#include <Server/ControllerMessages.h>

#include "MissionScript/MissionScript.h"

/*
 * Triggers.cpp
 *
 * A [Trigger] section of a story mission (MissionTrigger): its condition
 * and the events the condition listens to, its actions, its initial state
 * and whether it repeats. The tables below are the Cnd_ / Act_ keys the
 * section knows.
 */

namespace
{
	template <class T>
	TriggerCondition* NewCondition(MissionBase* mission)
	{
		return new T(mission);
	}

	template <class T>
	TriggerAction* NewAction(MissionBase* mission)
	{
		return new T(mission);
	}

	// A condition and the events it listens to (0 ends the list).
	struct ConditionType
	{
		const char* name;
		TriggerCondition* (*create)(MissionBase* mission);
		int events[3];
	};

	struct ActionType
	{
		const char* name;
		TriggerAction* (*create)(MissionBase* mission);
	};

	const ConditionType CONDITION_TYPES[] =
	{
		{ "Cnd_BaseEnter", NewCondition<Cnd_BaseEnter>, { CONTROLLER_MSG_BASE_ENTER } },
		{ "Cnd_BaseExit", NewCondition<Cnd_BaseExit>, { CONTROLLER_MSG_BASE_EXIT } },
		{ "Cnd_CargoScanned", NewCondition<Cnd_CargoScanned>, { CONTROLLER_MSG_SCAN_CARGO } },
		{ "Cnd_CharSelect", NewCondition<Cnd_CharSelect>, { CONTROLLER_MSG_GF_OBJ_SELECTED } },
		{ "Cnd_CommComplete", NewCondition<Cnd_CommComplete>, { CONTROLLER_MSG_COMM_COMPLETE } },
		{ "Cnd_CmpToPlane", NewCondition<Cnd_CmpToPlane>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_Destroyed", NewCondition<Cnd_Destroyed>, { CONTROLLER_MSG_OBJECT_DESTROYED } },
		{ "Cnd_DistCircle", NewCondition<Cnd_DistCircle>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_DistShip", NewCondition<Cnd_DistShip>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_DistVec", NewCondition<Cnd_DistVec>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_DistVecLbl", NewCondition<Cnd_DistVecLbl>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_EncLaunched", NewCondition<Cnd_EncLaunched>, { CONTENT_MSG_ENCOUNTER_LAUNCHED } },
		{ "Cnd_HasMsn", NewCondition<Cnd_HasMsn>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_HealthDec", NewCondition<Cnd_HealthDec>, { CONTROLLER_MSG_DAMAGE } },
		{ "Cnd_InSpace", NewCondition<Cnd_InSpace>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_InTradelane", NewCondition<Cnd_InTradelane>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_InZone", NewCondition<Cnd_InZone>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_JumpgateAct", NewCondition<Cnd_JumpgateAct>, { CONTENT_MSG_JUMPGATE_ACTIVATED } },
		{ "Cnd_JumpInComplete", NewCondition<Cnd_JumpInComplete>, { CONTROLLER_MSG_JUMP_IN_COMPLETE } },
		{ "Cnd_LaunchComplete", NewCondition<Cnd_LaunchComplete>, { CONTROLLER_MSG_LAUNCH_COMPLETE } },
		{ "Cnd_LocEnter", NewCondition<Cnd_LocEnter>, { CONTROLLER_MSG_LOCATION_ENTER } },
		{ "Cnd_LocExit", NewCondition<Cnd_LocExit>, { CONTROLLER_MSG_LOCATION_EXIT } },
		{ "Cnd_LootAcquired", NewCondition<Cnd_LootAcquired>, { CONTROLLER_MSG_TRACTORED } },
		{ "Cnd_MsnResponse", NewCondition<Cnd_MsnResponse>, { CONTROLLER_MSG_MISSION_RESPONSE } },
		{ "Cnd_NPCSystemEnter", NewCondition<Cnd_NPCSystemEnter>,
			{ CONTENT_MSG_SHIP_SYSTEM_ENTER, CONTROLLER_MSG_HEARTBEAT, CONTENT_MSG_NPC_CREATED } },
		{ "Cnd_NPCSystemExit", NewCondition<Cnd_NPCSystemExit>, { CONTENT_MSG_NPC_SYSTEM_EXIT } },
		{ "Cnd_PlayerLaunch", NewCondition<Cnd_PlayerLaunch>, { CONTROLLER_MSG_PLAYER_LAUNCH } },
		{ "Cnd_PlayerManeuver", NewCondition<Cnd_PlayerManeuver>, { CONTROLLER_MSG_MANEUVER } },
		{ "Cnd_PopUpDialog", NewCondition<Cnd_PopUpDialog>, { CONTROLLER_MSG_POPUP_DIALOG } },
		{ "Cnd_ProjHit", NewCondition<Cnd_ProjHit>, { CONTROLLER_MSG_DAMAGE } },
		{ "Cnd_ProjHitShipToLbl", NewCondition<Cnd_ProjHitShipToLbl>, { CONTROLLER_MSG_DAMAGE } },
		{ "Cnd_RTCDone", NewCondition<Cnd_RTCDone>, { CONTROLLER_MSG_RTC_DONE } },
		{ "Cnd_RumorHeard", NewCondition<Cnd_RumorHeard>, { CONTENT_MSG_RUMOR_HEARD } },
		{ "Cnd_SpaceEnter", NewCondition<Cnd_SpaceEnter>, { CONTROLLER_MSG_PLAYER_LAUNCHED } },
		{ "Cnd_SpaceExit", NewCondition<Cnd_SpaceExit>, { CONTROLLER_MSG_PLAYER_SHIP_DESTROYED } },
		{ "Cnd_SystemEnter", NewCondition<Cnd_SystemEnter>, { CONTROLLER_MSG_SYSTEM_ENTER } },
		{ "Cnd_SystemExit", NewCondition<Cnd_SystemExit>, { CONTROLLER_MSG_SYSTEM_EXIT } },
		{ "Cnd_TetherBroke", NewCondition<Cnd_TetherBroke>, { CONTENT_MSG_SHIP_TETHER } },
		{ "Cnd_Timer", NewCondition<Cnd_Timer>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_TLEntered", NewCondition<Cnd_TLEntered>, { CONTROLLER_MSG_TRADELANE_ENTER } },
		{ "Cnd_TLExited", NewCondition<Cnd_TLExited>, { CONTROLLER_MSG_TRADELANE_LEAVE } },
		{ "Cnd_True", NewCondition<Cnd_True>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_WatchTrigger", NewCondition<Cnd_WatchTrigger>, { CONTROLLER_MSG_HEARTBEAT } },
		{ "Cnd_WatchVibe", NewCondition<Cnd_WatchVibe>, { CONTROLLER_MSG_HEARTBEAT } },
	};

	const ActionType ACTION_TYPES[] =
	{
		{ "Act_ActTrig", NewAction<Act_ActTrig> },
		{ "Act_AddAmbient", NewAction<Act_AddAmbient> },
		{ "Act_AddRTC", NewAction<Act_AddRTC> },
		{ "Act_AdjAcct", NewAction<Act_AdjAcct> },
		{ "Act_AdjHealth", NewAction<Act_AdjHealth> },
		{ "Act_CallThorn", NewAction<Act_CallThorn> },
		{ "Act_ChangeState", NewAction<Act_ChangeState> },
		{ "Act_Cloak", NewAction<Act_Cloak> },
		{ "Act_DeactTrig", NewAction<Act_DeactTrig> },
		{ "Act_DebugMsg", NewAction<Act_DebugMsg> },
		{ "Act_Destroy", NewAction<Act_Destroy> },
		{ "Act_DisableEnc", NewAction<Act_DisableEnc> },
		{ "Act_DisableFriendlyFire", NewAction<Act_DisableFriendlyFire> },
		{ "Act_DisableTradelane", NewAction<Act_DisableTradelane> },
		{ "Act_DockRequest", NewAction<Act_DockRequest> },
		{ "Act_EnableEnc", NewAction<Act_EnableEnc> },
		{ "Act_EnableManeuver", NewAction<Act_EnableManeuver> },
		{ "Act_EtherComm", NewAction<Act_EtherComm> },
		{ "Act_ForceLand", NewAction<Act_ForceLand> },
		{ "Act_GCSClamp", NewAction<Act_GCSClamp> },
		{ "Act_GiveMB", NewAction<Act_GiveMB> },
		{ "Act_GiveNNObjs", NewAction<Act_GiveNNObjs> },
		{ "Act_GiveObjList", NewAction<Act_GiveObjList> },
		{ "Act_HostileClamp", NewAction<Act_HostileClamp> },
		{ "Act_Invulnerable", NewAction<Act_Invulnerable> },
		{ "Act_Jumper", NewAction<Act_Jumper> },
		{ "Act_LightFuse", NewAction<Act_LightFuse> },
		{ "Act_LockDock", NewAction<Act_LockDock> },
		{ "Act_LockManeuvers", NewAction<Act_LockManeuvers> },
		{ "Act_MarkObj", NewAction<Act_MarkObj> },
		{ "Act_MovePlayer", NewAction<Act_MovePlayer> },
		{ "Act_NagClamp", NewAction<Act_NagClamp> },
		{ "Act_NagDistLeaving", NewAction<Act_NagDistLeaving> },
		{ "Act_NagDistTowards", NewAction<Act_NagDistTowards> },
		{ "Act_NagGreet", NewAction<Act_NagGreet> },
		{ "Act_NagOff", NewAction<Act_NagOff> },
		{ "Act_NNPath", NewAction<Act_NNPath> },
		{ "Act_NNIds", NewAction<Act_NNIds> },
		{ "Act_PlayerCanDock", NewAction<Act_PlayerCanDock> },
		{ "Act_PlayerCanTradelane", NewAction<Act_PlayerCanTradelane> },
		{ "Act_PlayerEnemyClamp", NewAction<Act_PlayerEnemyClamp> },
		{ "Act_PlayerForm", NewAction<Act_PlayerForm> },
		{ "Act_PlayMusic", NewAction<Act_PlayMusic> },
		{ "Act_PlayNN", NewAction<Act_PlayNN> },
		{ "Act_PlaySoundEffect", NewAction<Act_PlaySoundEffect> },
		{ "Act_PilotParams", NewAction<Act_PilotParams> },
		{ "Act_PobjIdle", NewAction<Act_PobjIdle> },
		{ "Act_PopUpDialog", NewAction<Act_PopUpDialog> },
		{ "Act_SetPriority", NewAction<Act_SetPriority> },
		{ "Act_RandomPop", NewAction<Act_RandomPop> },
		{ "Act_RandomPopSphere", NewAction<Act_RandomPopSphere> },
		{ "Act_RelocateForm", NewAction<Act_RelocateForm> },
		{ "Act_RelocateShip", NewAction<Act_RelocateShip> },
		{ "Act_RemoveAmbient", NewAction<Act_RemoveAmbient> },
		{ "Act_RemoveCargo", NewAction<Act_RemoveCargo> },
		{ "Act_RemoveRTC", NewAction<Act_RemoveRTC> },
		{ "Act_RepChangeRequest", NewAction<Act_RepChangeRequest> },
		{ "Act_RevertCam", NewAction<Act_RevertCam> },
		{ "Act_RpopAttClamp", NewAction<Act_RpopAttClamp> },
		{ "Act_RpopTLAttacksEnabled", NewAction<Act_RpopTLAttacksEnabled> },
		{ "Act_Save", NewAction<Act_Save> },
		{ "Act_SendComm", NewAction<Act_SendComm> },
		{ "Act_SetFlee", NewAction<Act_SetFlee> },
		{ "Act_SetInitialPlayerPos", NewAction<Act_SetInitialPlayerPos> },
		{ "Act_SetLifeTime", NewAction<Act_SetLifeTime> },
		{ "Act_SetNNHidden", NewAction<Act_SetNNHidden> },
		{ "Act_SetNNObj", NewAction<Act_SetNNObj> },
		{ "Act_SetNNState", NewAction<Act_SetNNState> },
		{ "Act_SetOffer", NewAction<Act_SetOffer> },
		{ "Act_SetOrient", NewAction<Act_SetOrient> },
		{ "Act_SetRep", NewAction<Act_SetRep> },
		{ "Act_SetShipAndLoadout", NewAction<Act_SetShipAndLoadout> },
		{ "Act_SetTitle", NewAction<Act_SetTitle> },
		{ "Act_SetVibe", NewAction<Act_SetVibe> },
		{ "Act_SetVibeLbl", NewAction<Act_SetVibeLbl> },
		{ "Act_SetVibeLblToShip", NewAction<Act_SetVibeLblToShip> },
		{ "Act_SetVibeShipToLbl", NewAction<Act_SetVibeShipToLbl> },
		{ "Act_SetVibeOfferBaseHack", NewAction<Act_SetVibeOfferBaseHack> },
		{ "Act_SpawnFormation", NewAction<Act_SpawnFormation> },
		{ "Act_SpawnLoot", NewAction<Act_SpawnLoot> },
		{ "Act_SpawnShip", NewAction<Act_SpawnShip> },
		{ "Act_SpawnShipRel", NewAction<Act_SpawnShipRel> },
		{ "Act_SpawnSolar", NewAction<Act_SpawnSolar> },
		{ "Act_StartDialog", NewAction<Act_StartDialog> },
		{ "Act_StaticCam", NewAction<Act_StaticCam> },
	};
}

// The lines of a [Trigger] section after its nickname. A second Cnd_ line
// replaces the first condition and its events; "system" is read and ignored.
void MissionTrigger::read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		bool known = false;

		for (const ConditionType& type : CONDITION_TYPES)
		{
			if (ini.is_value(type.name))
			{
				delete condition;
				events.clear();
				condition = type.create(mission);
				condition->read(ini);
				for (int event : type.events)
				{
					if (event != 0)
					{
						events.push_back(event);
					}
				}
				condition->set_trigger(id);
				known = true;
				break;
			}
		}
		if (known)
		{
			continue;
		}

		for (const ActionType& type : ACTION_TYPES)
		{
			if (ini.is_value(type.name))
			{
				TriggerAction* action = type.create(mission);

				action->read(ini);
				actions.push_back(action);
				action->set_trigger(id);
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
			const char* value = ini.get_value_string(0);

			if (!_stricmp("ACTIVE", value))
			{
				state = ACTIVE;
			}
			else if (!_stricmp("INACTIVE", value))
			{
				state = INACTIVE;
			}
			else if (!_stricmp("COMPLETE", value))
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

// A condition that holds fires the trigger: the actions are executed, a
// repeatable trigger is active again.
void MissionTrigger::fire(int event, const void* data)
{
	if (state == ACTIVE && condition->test(event, data))
	{
		state = COMPLETE;
		for (TriggerAction* action : actions)
		{
			action->execute();
		}

		if (repeatable)
		{
			activate();
		}
	}
}

// The [TriggerSave] state of the trigger: its condition's.
void MissionTrigger::save(FILE* file)
{
	condition->save(file);
}

// Deletes the condition and the actions.
void MissionTrigger::delete_parts()
{
	delete condition;

	for (TriggerAction* action : actions)
	{
		delete action;
	}
}

// The trigger is active (again): its condition starts.
void MissionTrigger::activate()
{
	state = ACTIVE;
	if (condition)
	{
		condition->activate();
	}
}
