#include <Common/AIOps.h>
#include <Server/Space/SpaceMessages.h>

#include "ContentInternal.h"
#include "Directives.h"
#include "GcsClasses.h"
#include "MissionBases.h"
#include "PlayerClasses.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * BattleEncounter.cpp
 *
 * The state machine of a battle. When the mission starts it, the players are
 * guided to the pre battle (if the battle has one): its ships spawn when a
 * player comes near, group after group; when its ships are dealt with (a
 * time, a number of ships or their health, as the description says) the
 * players are guided on to the main battle, whose solars spawn as they
 * approach and whose ships spawn when they arrive. Critical loot the battle
 * drops has to be destroyed, tractored in or brought back to the offering
 * base. Players who leave the battle get a return timer; when it runs out,
 * the loot is lost or the players die, the battle fails.
 *
 * In every state the encounter keeps the players' objectives up to date,
 * passes its comm conditions on to the comm manager and handles the players
 * coming and going.
 */

namespace
{
	// The ids of the encounter's triggers (TriggerMessage::trigger).
	enum
	{
		TRIGGER_PLAYERS_LEFT,			// the players left the battle
		TRIGGER_PLAYERS_BACK,			// ... they came back
		TRIGGER_GIVE_UP,				// ... the return time ran out
		TRIGGER_PRE_BATTLE_ALERT,
		TRIGGER_PRE_BATTLE_NEAR,		// a player is near the pre battle
		TRIGGER_PRE_BATTLE_SPAWN,		// the next group of the pre battle
		TRIGGER_PRE_BATTLE_END,			// the pre battle's end (PreBattleSpawner::end_kind)
		TRIGGER_MAIN_BATTLE_APPROACH,	// a player approaches the main battle: its solars spawn
		TRIGGER_MAIN_BATTLE_ALERT,
		TRIGGER_MAIN_BATTLE_CLOSE,		// a player is near the main battle: its ships spawn
		TRIGGER_MAIN_BATTLE_SPAWN,		// the next group of the main battle
	};

	// The interval of the return timer's updates.
	const float RETURN_TIME_INTERVAL = 5.0f;
}

// ---- Helpers ----------------------------------------------------------------

const TriggerMessage* BattleEncounter::get_trigger(const SMEventData* event, unsigned int id)
{
	const TriggerMessage* trigger = static_cast<const TriggerMessage*>(GetStateMessage(event, get_state(), SMM_TRIGGER));
	if (trigger == nullptr || trigger->trigger != id)
	{
		return nullptr;
	}
	if (trigger->last)
	{
		remove_trigger(trigger->get_sender());
	}
	return trigger;
}

MPlayer* BattleEncounter::get_trigger_player(const TriggerMessage* trigger)
{
	return FindPlayerByShip(trigger->object);
}

bool BattleEncounter::clear_for_end()
{
	if (!objectives.empty() &&
		(objectives.size() != 1 || find_objective(OBJECTIVE_RETURN_TO_BATTLE) == objectives.end()))
	{
		return false;
	}
	if (objectives.size() == 1)
	{
		remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
		left_time = -1.0f;
	}
	return true;
}

void BattleEncounter::go_to_main_battle(int comm_event)
{
	desc->spawner.start_conditions(comm_event, this, nullptr);
	desc->pre_battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE]->set_target(desc->system->get_id(), OBJECTIVE_MARKER_VALUE,
		desc->main_position());
	insert_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, desc->pre_battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE],
		objectives.begin());
	set_state(ENCOUNTER_TO_MAIN_BATTLE);
}

void BattleEncounter::drop_loot(const EncounterLoot* item)
{
	LootStateMessage drop(MSG_DROP_LOOT, item->get_object(), FindPlayer(item->client)->get_ship_id());
	send_immediate_message(&drop, loot->get_id());
}

// ---- The state machine ------------------------------------------------------

bool BattleEncounter::handle_event(const SMEventData* event, const int& state)
{
	switch (state)
	{
	case SM_ANY_STATE:
		return on_any_state(event);
	case ENCOUNTER_START:
		on_start(event, state);
		break;
	case ENCOUNTER_WAIT:
		on_wait(event, state);
		break;
	case ENCOUNTER_READY:
		on_ready(event, state);
		break;
	case ENCOUNTER_BEGIN:
		return on_begin(event);
	case ENCOUNTER_TO_PRE_BATTLE:
		return on_to_pre_battle(event);
	case ENCOUNTER_PRE_BATTLE:
		return on_pre_battle(event);
	case ENCOUNTER_TO_MAIN_BATTLE:
		return on_to_main_battle(event);
	case ENCOUNTER_MAIN_BATTLE:
		return on_main_battle(event);
	case ENCOUNTER_LOOT:
		return on_loot(event);
	case ENCOUNTER_SUCCESS:
	case ENCOUNTER_FAILED:
	case ENCOUNTER_DONE:
		return on_end(event, state);
	}
	return false;
}

// What every state handles: the players' objectives, the comm conditions, the
// players coming and going, the critical loot appearing, the players' deaths,
// the players leaving the battle and coming back, a ship's loot.
bool BattleEncounter::on_any_state(const SMEventData* event)
{
	if (GetControllerData(event, CONTROLLER_MSG_HEARTBEAT) != nullptr)
	{
		update_objectives();
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_ENCOUNTER_RULE))
	{
		GcsCopyableSequence* rule = static_cast<const EncounterRuleMessage*>(message)->rule;
		if (rule->is_valid())
		{
			GcsManager::ms_Singleton->add_sequence(rule);
		}
		return true;
	}

	if (const PlayerLaunchedMessage* data =
		static_cast<const PlayerLaunchedMessage*>(GetControllerData(event, CONTROLLER_MSG_PLAYER_LAUNCHED)))
	{
		on_player_entered(data->client, data->system);
		return true;
	}

	if (const SystemEnterMessage* data =
		static_cast<const SystemEnterMessage*>(GetControllerData(event, CONTROLLER_MSG_SYSTEM_ENTER)))
	{
		on_player_entered(data->client, data->system);
		return true;
	}

	if (const unsigned int* client =
		static_cast<const unsigned int*>(GetControllerData(event, CONTROLLER_MSG_GROUP_MEMBER_ADDED)))
	{
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		if (players.find(*client) != players.end())
		{
			on_player_ship(*client);
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_ENCOUNTER_EVENT))
	{
		// A player of the mission: his marks and carried loot go.
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		std::map<unsigned int, MPlayer*>::const_iterator it =
			players.find(static_cast<const EncounterEventMessage*>(message)->value);
		if (it != players.end())
		{
			std::vector<MPlayer*> list;
			list.push_back(it->second);
			on_players_changed(&list);
		}
		return true;
	}

	if (const unsigned int* client =
		static_cast<const unsigned int*>(GetControllerData(event, CONTROLLER_MSG_CHARACTER_LOADED)))
	{
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		std::map<unsigned int, MPlayer*>::const_iterator it = players.find(*client);
		if (it != players.end())
		{
			on_player(it->second);
		}
		return true;
	}

	if (const unsigned int* ship = static_cast<const unsigned int*>(GetControllerData(event, CONTROLLER_MSG_DOCKED)))
	{
		// In single player a player of the mission who docks once the battle
		// is engaged fails it.
		if (pub::SinglePlayer() && engaged)
		{
			MPlayer* player = FindPlayerByShip(*ship);
			if (player != nullptr)
			{
				const std::map<unsigned int, MPlayer*>& players = get_player_map();
				if (players.find(player->get_client()) != players.end())
				{
					result = 13;
					set_state(ENCOUNTER_FAILED);
				}
			}
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_CREATED))
	{
		// The critical loot is out: the other objectives end and the loot's
		// objective starts (or gets the new loot).
		EncounterLoot* item = static_cast<EncounterLoot*>(loot->find(static_cast<const LootStateMessage*>(message)->object));
		if (item->kind == PART_CRITICAL_LOOT)
		{
			start_main_battle();
			start_solars();
			set_state(ENCOUNTER_LOOT);

			int type;
			switch (item->goal)
			{
			case LOOT_GOAL_DESTROY:
				type = OBJECTIVE_DESTROY_LOOT;
				break;
			case LOOT_GOAL_TRACTOR:
			case LOOT_GOAL_RETURN:
				type = OBJECTIVE_TRACTOR_LOOT;
				break;
			default:
				return true;
			}

			Vector at;
			Matrix orientation;
			unsigned int system;
			pub::SpaceObj::GetLocation(item->get_object(), at, orientation);
			pub::SpaceObj::GetSystem(item->object, system);

			std::vector<EncounterObjective*>::iterator it = find_objective(type);
			if (it != objectives.end())
			{
				EncounterObjectList list = loot->find(item->goal, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
				EncounterObjective* objective = *it;
				static_cast<EncounterObjectsObjective*>(objective)->set_objects(&list, &get_players(), OBJECT_TARGET,
					system, at);
				restart_objective(objective->get_type());
			}
			else
			{
				EncounterObjectList list;
				list.push_back(item);
				static_cast<EncounterObjectsObjective*>(desc->spawner.table[type])->set_objects(&list, &get_players(),
					OBJECT_TARGET, system, at);
				add_objective(type, desc->spawner.table[type]);
			}
		}
		return true;
	}

	if (const ObjectDestroyedMessage* kill =
		static_cast<const ObjectDestroyedMessage*>(GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED)))
	{
		// A player died near the battle: the battle fails when no player of
		// the mission is left.
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		std::map<unsigned int, MPlayer*>::const_iterator it = players.find(kill->ownerPlayer);
		if (it != players.end())
		{
			const Vector offset = kill->position - position;
			if (offset.y * offset.y + offset.z * offset.z + offset.x * offset.x < 1.0e8f && mission->dec_players_left() <= 0)
			{
				desc->spawner.start_conditions(COMM_GLOBAL_FAIL_OTHER, this, it->second);
				result = pub::SinglePlayer() ? 2 : 3;
				set_state(ENCOUNTER_FAILED);
			}
		}
		return true;
	}

	const unsigned int system = desc->system->get_id();

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_PLAYERS_LEFT))
	{
		left_time = static_cast<float>(GetGameTime());
		desc->spawner.start_conditions(COMM_LEFT_COMBAT_AREA, this, get_trigger_player(trigger));

		// As shipped: the timed objective gets the string id of the rule's
		// text, not its parameters.
		EncounterTimedObjective* objective = new EncounterTimedObjective;
		objective->strid = desc->spawner.table[OBJECTIVE_RETURN_TO_BATTLE]->strid;
		objective->set_target(static_cast<int>(g_battle_return_time), system, OBJECTIVE_MARKER_VALUE, position);
		insert_objective(OBJECTIVE_RETURN_TO_BATTLE, objective, objectives.begin());

		add_trigger(new PlayerNearTrigger(TRIGGER_PLAYERS_BACK, get_id(), system, position, radius - 250.0f,
			&get_players()));
		add_trigger(new TimerTrigger(TRIGGER_GIVE_UP, get_id(), g_battle_return_time));

		StateMachineMessage update(MSG_RETURN_TIME);
		send_delayed_message_to_me(&update, RETURN_TIME_INTERVAL, SM_SCOPE_ANY_STATE, 0);
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_PLAYERS_BACK))
	{
		desc->spawner.start_conditions(COMM_REENTERED_COMBAT_AREA, this, get_trigger_player(trigger));
		send_temporary_objectives();

		std::vector<EncounterObjective*>::iterator it = find_objective(OBJECTIVE_RETURN_TO_BATTLE);
		if (it != objectives.end())
		{
			EncounterObjective* objective = *it;
			remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
			delete objective;
		}

		add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, position, radius + 250.0f,
			&get_players()));
		left_time = -1.0f;
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_GIVE_UP))
	{
		if (left_time != -1.0f && GetTimeDifference(left_time, GetGameTime()) >= g_battle_return_time - 1.0f)
		{
			desc->spawner.start_conditions(COMM_GLOBAL_FAIL_COMBAT_RANGE, this, get_trigger_player(trigger));
			result = pub::SinglePlayer() ? 11 : 12;
			set_state(ENCOUNTER_FAILED);
			left_time = -1.0f;
		}
		return true;
	}

	if (GetStateMessage(event, get_state(), MSG_RETURN_TIME) != nullptr)
	{
		// The return objective shows the seconds left.
		if (left_time == -1.0f)
		{
			return true;
		}

		std::vector<EncounterObjective*>::iterator it = find_objective(OBJECTIVE_RETURN_TO_BATTLE);
		if (it == objectives.end())
		{
			return true;
		}
		const int elapsed = static_cast<int>(GetTimeDifference(left_time, GetGameTime()));
		EncounterObjective* objective = *it;
		remove_objective(OBJECTIVE_RETURN_TO_BATTLE);

		const float left = g_battle_return_time - elapsed;
		if (left > 0.0f)
		{
			static_cast<EncounterTimedObjective*>(objective)->set_target(static_cast<int>(left), system, OBJECTIVE_MARKER_VALUE,
				position);
			insert_objective(OBJECTIVE_RETURN_TO_BATTLE, objective, objectives.begin());

			StateMachineMessage update(MSG_RETURN_TIME);
			send_delayed_message_to_me(&update, RETURN_TIME_INTERVAL, SM_SCOPE_ANY_STATE, 0);
		}
		else
		{
			delete objective;
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SHIP_DESTROYED))
	{
		on_ship_destroyed(ships->find(static_cast<const ShipStateMessage*>(message)->object));
		return true;
	}

	return false;
}

// The battle starts: the players are guided to the pre battle or the main
// battle.
bool BattleEncounter::on_begin(const SMEventData* event)
{
	if (!IsEnterEvent(event))
	{
		return false;
	}

	StateMachineMessage started(MSG_ENCOUNTER_STARTED);
	send_immediate_message(&started, mission->StateMachineGroup::get_id());

	const unsigned int system = desc->system->get_id();
	if (desc->pre_battle.active)
	{
		desc->spawner.table[OBJECTIVE_GUIDE_TO_PRE_BATTLE]->set_target(system, OBJECTIVE_MARKER_VALUE, desc->pre_battle.position);
		add_objective(OBJECTIVE_GUIDE_TO_PRE_BATTLE, desc->spawner.table[OBJECTIVE_GUIDE_TO_PRE_BATTLE]);
		set_state(ENCOUNTER_TO_PRE_BATTLE);
	}
	else
	{
		desc->spawner.table[OBJECTIVE_GUIDE_TO_MAIN_BATTLE]->set_target(system, OBJECTIVE_MARKER_VALUE, desc->main_position());
		add_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, desc->spawner.table[OBJECTIVE_GUIDE_TO_MAIN_BATTLE]);
		set_state(ENCOUNTER_TO_MAIN_BATTLE);
	}
	radius = BATTLE_RADIUS;

	for (MPlayer* player : get_players())
	{
		if (player->has_ship())
		{
			on_player_entered(player->get_client(), player->get_system()->get_id());
		}
	}
	return true;
}

bool BattleEncounter::on_to_pre_battle(const SMEventData* event)
{
	const unsigned int system = desc->system->get_id();

	if (IsEnterEvent(event))
	{
		position = desc->pre_battle.position;
		add_state_trigger(new PlayerNearTrigger(TRIGGER_PRE_BATTLE_NEAR, get_id(), system, desc->pre_battle.position,
			BATTLE_SHIP_SPAWN_RANGE, &get_players()));
		add_state_trigger(new PlayerNearTrigger(TRIGGER_PRE_BATTLE_ALERT, get_id(), system, desc->pre_battle.position,
			BATTLE_ALERT_RANGE, &get_players()));
		return true;
	}

	if (get_trigger(event, TRIGGER_PRE_BATTLE_ALERT) != nullptr)
	{
		AddEncounterZone(desc->system->get_id(), desc->pre_battle.position, BATTLE_ALERT_RANGE);
		engaged = true;
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_PRE_BATTLE_NEAR))
	{
		desc->spawner.start_conditions(COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE, this, get_trigger_player(trigger));
		remove_objective(OBJECTIVE_GUIDE_TO_PRE_BATTLE);
		set_state(ENCOUNTER_PRE_BATTLE);
		return true;
	}

	return false;
}

bool BattleEncounter::on_pre_battle(const SMEventData* event)
{
	PreBattleSpawner& battle = desc->pre_battle;

	if (IsEnterEvent(event))
	{
		add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), desc->system->get_id(), battle.position,
			radius + 250.0f, &get_players()));

		// The first group spawns now, the timed ones later.
		if (!battle.groups.empty())
		{
			spawn_group(battle.groups.front().get_id(), &battle, TRIGGER_PRE_BATTLE_SPAWN);
			for (EncounterShipGroups::iterator it = battle.groups.begin() + 1; it != battle.groups.end(); ++it)
			{
				if (it->spawn_kind == SPAWN_AFTER_START)
				{
					EncounterValueMessage spawn(it->get_id());
					send_delayed_message_to_me(&spawn, static_cast<float>(it->spawn_value), SM_SCOPE_CURRENT_STATE, 0);
				}
			}
		}

		switch (battle.end_kind)
		{
		case 1:
			add_state_trigger(new TimerTrigger(TRIGGER_PRE_BATTLE_END, get_id(), static_cast<float>(battle.end_value)));
			break;
		case 2:
			add_state_trigger(new ShipCountTrigger(TRIGGER_PRE_BATTLE_END, get_id(), &ships->ships, battle.end_value));
			break;
		case 3:
			add_state_trigger(new ShipHealthTrigger(TRIGGER_PRE_BATTLE_END, get_id(), &ships->ships, battle.end_value,
				SHIP_ROLE_BIG));
			break;
		}
		return true;
	}

	if (get_trigger(event, TRIGGER_PRE_BATTLE_END) != nullptr)
	{
		// When every group is out the players go on: to the main battle, or
		// the encounter succeeds without one.
		if (!battle.groups.has_waiting())
		{
			if (!ships->find(0, OBJECT_ALIVE, 0).empty())
			{
				go_to_main_battle(COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN);
			}
			else if (desc->main_battle.groups.has_waiting())
			{
				go_to_main_battle(COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN);
			}
			else
			{
				set_state(ENCOUNTER_SUCCESS);
			}
		}
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_PRE_BATTLE_SPAWN))
	{
		if (battle.groups.has_waiting() || has_ship_objectives())
		{
			spawn_group(trigger->object, &battle, TRIGGER_PRE_BATTLE_SPAWN);
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SPAWN_GROUP))
	{
		spawn_group(static_cast<const EncounterValueMessage*>(message)->value, &battle, TRIGGER_PRE_BATTLE_SPAWN);
		return true;
	}

	if (GetStateMessage(event, get_state(), MSG_SHIP_GROUP_DESTROYED) != nullptr)
	{
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SHIP_LAST_DESTROYED))
	{
		on_ship_group_destroyed(static_cast<const ShipStateMessage*>(message)->object);
		if (!battle.groups.has_waiting() && clear_for_end())
		{
			if (desc->main_battle.groups.has_waiting())
			{
				// As shipped: here the guide objective keeps its old place.
				desc->spawner.start_conditions(COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN, this, nullptr);
				add_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE]);
				set_state(ENCOUNTER_TO_MAIN_BATTLE);
			}
			else
			{
				set_state(ENCOUNTER_SUCCESS);
			}
		}
		return true;
	}

	if (IsExitEvent(event))
	{
		// On to the main battle: its ships go there and wait.
		if (get_next_state() == ENCOUNTER_TO_MAIN_BATTLE)
		{
			radius = BATTLE_OUTER_RADIUS;

			COMPTR<NpcDirective> stay;
			CreateDirective(NPC_DIRECTIVE_STAY_IN_RANGE, stay);
			static_cast<NpcStayInRangeDirective*>(stay.ptr)->set_target(desc->main_position(), BATTLE_STAY_RANGE);

			COMPTR<NpcDirective> go;
			CreateDirective(NPC_DIRECTIVE_GOTO_VEC, go);
			static_cast<NpcGotoDirective*>(go.ptr)->set_target(desc->main_position(), 750.0f, NO_TIME, 0, false, true);

			const EncounterObjectList list = ships->find(0, OBJECT_ALIVE, 0);
			for (EncounterObject* ship : list)
			{
				NpcDirectives* npc = ship->npc;
				BreakFormation(npc);
				npc->cancel_directives();
				npc->add_directive(stay);
				npc->add_directive(go);
				npc->restart_directives();
			}
		}
		return true;
	}

	return false;
}

bool BattleEncounter::on_to_main_battle(const SMEventData* event)
{
	const unsigned int system = desc->system->get_id();

	if (IsEnterEvent(event))
	{
		// The objectives at the old centre move with it.
		const Vector target = desc->main_position();
		const Vector old = position;
		for (EncounterObjective* objective : objectives)
		{
			Vector at;
			if (objective->get_position(at) && at.equal(old, 1.0f))
			{
				objective->set_position(target);
			}
		}
		position = target;

		if (desc->pre_battle.active)
		{
			add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, desc->main_position(),
				radius + 250.0f, &get_players()));
		}
		add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_APPROACH, get_id(), system, desc->main_position(),
			BATTLE_SOLAR_SPAWN_RANGE, &get_players()));
		add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_ALERT, get_id(), system, desc->main_position(),
			BATTLE_ALERT_RANGE, &get_players()));
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SHIP_LAST_DESTROYED))
	{
		on_ship_group_destroyed(static_cast<const ShipStateMessage*>(message)->object);
		if (!desc->main_battle.groups.has_waiting() && !has_ship_objectives() && !has_loot_objectives())
		{
			set_state(ENCOUNTER_SUCCESS);
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SOLAR_DESTROYED))
	{
		// The solar objective of its kind ends with its last target; the
		// encounter succeeds when nothing else is left to do.
		EncounterSolar* solar = static_cast<EncounterSolar*>(
			solars->find(static_cast<const SolarStateMessage*>(message)->object));
		if (!solars->find(solar->kind, OBJECT_ALIVE, OBJECT_TARGET).empty())
		{
			return true;
		}
		switch (solar->kind)
		{
		case 0:
			remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
			break;
		case 1:
			remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);
			break;
		}
		if (!solars->find(-1, OBJECT_ALIVE, OBJECT_TARGET).empty())
		{
			return true;
		}
		if (objectives.size() == 1 && find_objective(OBJECTIVE_DONT_KILL_SHIPS) != objectives.end())
		{
			remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
		}
		if (!desc->main_battle.groups.has_waiting() && !has_loot_objectives() && !has_ship_objectives())
		{
			if (find_objective(OBJECTIVE_RETURN_TO_BATTLE) != objectives.end())
			{
				remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
				left_time = -1.0f;
			}
			set_state(ENCOUNTER_SUCCESS);
		}
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_MAIN_BATTLE_APPROACH))
	{
		desc->spawner.start_conditions(COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE, this, get_trigger_player(trigger));
		spawn_solars(&desc->main_solars.groups);
		add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_CLOSE, get_id(), system, desc->main_position(),
			BATTLE_SHIP_SPAWN_RANGE, &get_players()));
		return true;
	}

	if (get_trigger(event, TRIGGER_MAIN_BATTLE_ALERT) != nullptr)
	{
		AddEncounterZone(desc->system->get_id(), desc->main_position(), BATTLE_ALERT_RANGE);
		engaged = true;
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_MAIN_BATTLE_CLOSE))
	{
		desc->spawner.start_conditions(COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE, this, get_trigger_player(trigger));
		set_state(ENCOUNTER_MAIN_BATTLE);
		return true;
	}

	if (IsExitEvent(event))
	{
		remove_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE);
		return true;
	}

	return false;
}

bool BattleEncounter::on_main_battle(const SMEventData* event)
{
	BattleShipSpawner& battle = desc->main_battle;
	const unsigned int system = desc->system->get_id();

	if (IsEnterEvent(event))
	{
		radius = BATTLE_RADIUS;

		// The solars to destroy.
		EncounterObjectList defensive = solars->find(1, OBJECT_ALIVE, OBJECT_TARGET);
		if (!defensive.empty())
		{
			EncounterObjective* objective = desc->main_solars.table[OBJECTIVE_KILL_OTHER_SOLARS];
			static_cast<EncounterObjectsObjective*>(objective)->set_objects(&defensive, &get_players(), OBJECT_TARGET,
				system, position);
			add_objective(OBJECTIVE_KILL_OTHER_SOLARS, objective);
		}

		EncounterObjectList big = solars->find(0, OBJECT_ALIVE, OBJECT_TARGET);
		if (!big.empty())
		{
			EncounterObjective* objective = desc->main_solars.table[OBJECTIVE_KILL_BIG_SOLAR];
			static_cast<EncounterObjectsObjective*>(objective)->set_objects(&big, &get_players(), OBJECT_TARGET,
				system, position);
			add_objective(OBJECTIVE_KILL_BIG_SOLAR, objective);
		}

		// The first group spawns now unless it is a timed one; the timed ones
		// later.
		if (!battle.groups.empty())
		{
			if (battle.groups.front().spawn_kind != SPAWN_AFTER_START)
			{
				spawn_group(battle.groups.front().get_id(), &battle, TRIGGER_MAIN_BATTLE_SPAWN);
			}
			for (EncounterShipGroup& group : battle.groups)
			{
				if (group.spawn_kind == SPAWN_AFTER_START)
				{
					EncounterValueMessage spawn(group.get_id());
					send_delayed_message_to_me(&spawn, static_cast<float>(group.spawn_value), SM_SCOPE_CURRENT_STATE, 0);
				}
			}
		}

		add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, desc->main_position(),
			radius + 250.0f, &get_players()));
		return true;
	}

	if (const TriggerMessage* trigger = get_trigger(event, TRIGGER_MAIN_BATTLE_SPAWN))
	{
		if (battle.groups.has_waiting() || has_ship_objectives())
		{
			spawn_group(trigger->object, &battle, TRIGGER_MAIN_BATTLE_SPAWN);
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SPAWN_GROUP))
	{
		spawn_group(static_cast<const EncounterValueMessage*>(message)->value, &battle, TRIGGER_MAIN_BATTLE_SPAWN);
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SHIP_LAST_DESTROYED))
	{
		on_ship_group_destroyed(static_cast<const ShipStateMessage*>(message)->object);
		if (!battle.groups.has_waiting() && clear_for_end())
		{
			set_state(ENCOUNTER_SUCCESS);
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_SOLAR_DESTROYED))
	{
		EncounterSolar* solar = static_cast<EncounterSolar*>(
			solars->find(static_cast<const SolarStateMessage*>(message)->object));
		if (solars->find(solar->kind, OBJECT_ALIVE, OBJECT_TARGET).empty())
		{
			switch (solar->kind)
			{
			case 0:
				remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
				break;
			case 1:
				remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);
				break;
			}
			if (objectives.size() == 1 && find_objective(OBJECTIVE_DONT_KILL_SHIPS) != objectives.end())
			{
				remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
			}
			if (!battle.groups.has_waiting() && clear_for_end())
			{
				set_state(ENCOUNTER_SUCCESS);
			}
		}
		return true;
	}

	return false;
}

// The critical loot: destroyed, tractored in or brought back to the
// offering base.
bool BattleEncounter::on_loot(const SMEventData* event)
{
	if (IsEnterEvent(event) || GetControllerData(event, CONTROLLER_MSG_DOCKED) != nullptr)
	{
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_ENCOUNTER_EVENT))
	{
		// A player of the mission in space drops the loot he carries.
		const unsigned int client = static_cast<const EncounterEventMessage*>(message)->value;
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		std::map<unsigned int, MPlayer*>::const_iterator it = players.find(client);
		if (it != players.end() && it->second->has_ship())
		{
			const EncounterObjectList list = loot->find(0, PART_CRITICAL_LOOT, 0, OBJECT_CARRIED, client);
			if (!list.empty())
			{
				drop_loot(static_cast<const EncounterLoot*>(list.front()));
			}
		}
		return false;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_TRACTORED))
	{
		const LootStateMessage* tractored = static_cast<const LootStateMessage*>(message);
		EncounterLoot* item = static_cast<EncounterLoot*>(loot->find(tractored->object));
		switch (item->goal)
		{
		case LOOT_GOAL_DESTROY:
			// Not to be kept: it goes back into space.
			drop_loot(item);
			break;

		case LOOT_GOAL_RETURN:
		{
			// A player of the mission has it: bring it to the offering base.
			MPlayer* player = FindPlayerByShip(tractored->value);
			const std::map<unsigned int, MPlayer*>& players = get_player_map();
			if (players.find(player->get_client()) == players.end())
			{
				drop_loot(item);
				break;
			}

			remove_objective(OBJECTIVE_TRACTOR_LOOT);

			MPlayer* owner = FindPlayer(item->client);
			BaseInfo* base = FindBaseInfo(desc->offer_base);
			Vector from = owner->get_ship()->get_position();
			const unsigned int dock = base->find_dock_object(from);

			Vector at;
			Matrix orientation;
			pub::SpaceObj::GetLocation(dock, at, orientation);

			std::vector<unsigned int> ids;
			ids.push_back(dock);
			EncounterObjective* objective = desc->spawner.table[OBJECTIVE_RETURN_LOOT];
			static_cast<EncounterObjectsObjective*>(objective)->set_object_ids(ids, &get_players(),
				base->get_system()->get_id(), at);
			add_objective(OBJECTIVE_RETURN_LOOT, objective);
			break;
		}

		case LOOT_GOAL_TRACTOR:
		{
			MPlayer* player = FindPlayerByShip(tractored->value);
			const std::map<unsigned int, MPlayer*>& players = get_player_map();
			if (players.find(player->get_client()) != players.end())
			{
				remove_objective(OBJECTIVE_TRACTOR_LOOT);
				set_state(ENCOUNTER_SUCCESS);
			}
			else
			{
				drop_loot(item);
			}
			break;
		}
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_DROPPED))
	{
		// The loot is in space again: its objective is about it again.
		EncounterLoot* item = static_cast<EncounterLoot*>(loot->find(static_cast<const LootStateMessage*>(message)->object));
		if (item->goal != LOOT_GOAL_DESTROY && item->goal != LOOT_GOAL_TRACTOR && item->goal != LOOT_GOAL_RETURN)
		{
			return true;
		}

		Vector at;
		Matrix orientation;
		unsigned int system;
		pub::SpaceObj::GetLocation(item->object, at, orientation);
		pub::SpaceObj::GetSystem(item->get_object(), system);

		if (item->goal == LOOT_GOAL_RETURN)
		{
			remove_objective(OBJECTIVE_RETURN_LOOT);
			remove_objective(OBJECTIVE_TRACTOR_LOOT);

			EncounterObjectList list;
			list.push_back(item);
			EncounterObjective* objective = desc->spawner.table[OBJECTIVE_TRACTOR_LOOT];
			static_cast<EncounterObjectsObjective*>(objective)->set_objects(&list, &get_players(), OBJECT_TARGET,
				system, at);
			add_objective(OBJECTIVE_TRACTOR_LOOT, objective);
		}
		else
		{
			const int type = item->goal == LOOT_GOAL_DESTROY ? OBJECTIVE_DESTROY_LOOT : OBJECTIVE_TRACTOR_LOOT;
			std::vector<EncounterObjective*>::iterator it = find_objective(type);
			if (it == objectives.end())
			{
				return true;
			}
			EncounterObjectList list = loot->find(item->goal, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
			EncounterObjectsObjective* objective = static_cast<EncounterObjectsObjective*>(*it);
			objective->set_objects(&list, &get_players(), OBJECT_TARGET, system, at);
			restart_objective(objective->get_type());
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_DESTROYED))
	{
		// Shot: the goal of a loot to destroy, the failure of the others.
		const LootStateMessage* destroyed = static_cast<const LootStateMessage*>(message);
		switch (static_cast<EncounterLoot*>(loot->find(destroyed->object))->goal)
		{
		case LOOT_GOAL_DESTROY:
			remove_objective(OBJECTIVE_DESTROY_LOOT);
			set_state(ENCOUNTER_SUCCESS);
			break;
		case LOOT_GOAL_TRACTOR:
			remove_objective(OBJECTIVE_TRACTOR_LOOT);
			desc->spawner.start_conditions(COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT, this,
				FindPlayerByShip(destroyed->value));
			result = 4;
			set_state(ENCOUNTER_FAILED);
			break;
		case LOOT_GOAL_RETURN:
			remove_objective(OBJECTIVE_TRACTOR_LOOT);
			desc->spawner.start_conditions(COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT, this,
				FindPlayerByShip(destroyed->value));
			result = 5;
			set_state(ENCOUNTER_FAILED);
			break;
		}
		return true;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_VANISHED))
	{
		switch (static_cast<EncounterLoot*>(loot->find(static_cast<const LootStateMessage*>(message)->object))->goal)
		{
		case LOOT_GOAL_DESTROY:
			result = 6;
			break;
		case LOOT_GOAL_TRACTOR:
			result = 7;
			break;
		case LOOT_GOAL_RETURN:
			result = 8;
			break;
		}
		set_state(ENCOUNTER_FAILED);
		return true;
	}

	if (const ObjectDestroyedMessage* kill =
		static_cast<const ObjectDestroyedMessage*>(GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED)))
	{
		// The player who carried the loot died.
		const std::map<unsigned int, MPlayer*>& players = get_player_map();
		if (players.find(kill->ownerPlayer) != players.end())
		{
			const EncounterObjectList list = loot->find(0, PART_CRITICAL_LOOT, 0, 0, 0);
			const EncounterLoot* item = list.empty() ? nullptr : static_cast<const EncounterLoot*>(list.front());
			if (item != nullptr && item->state == OBJECT_CARRIED && item->client == kill->ownerPlayer)
			{
				result = 9;
				set_state(ENCOUNTER_FAILED);
			}
		}
		return false;
	}

	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_LOOT_DOCKED))
	{
		// The loot to bring back docked: at the offering base it is done.
		const LootPlayerMessage* docked = static_cast<const LootPlayerMessage*>(message);
		if (static_cast<EncounterLoot*>(loot->find(docked->object))->goal != LOOT_GOAL_RETURN)
		{
			return true;
		}
		if (docked->target == desc->offer_base)
		{
			remove_objective(OBJECTIVE_RETURN_LOOT);
			set_state(ENCOUNTER_SUCCESS);
			return true;
		}
		result = 10;
		set_state(ENCOUNTER_FAILED);
		return true;
	}

	return false;
}

// The end: after a delay the mission hears of it (success: the reward text
// first), then the encounter ends.
bool BattleEncounter::on_end(const SMEventData* event, int state)
{
	if (IsEnterEvent(event))
	{
		if (state == ENCOUNTER_DONE)
		{
			clean_up();
			return true;
		}

		if (state == ENCOUNTER_SUCCESS)
		{
			desc->spawner.start_conditions(COMM_GLOBAL_SUCCESS, this, nullptr);
		}
		StateMachineMessage timeout(SMM_TIMEOUT);
		send_delayed_message_to_me(&timeout, BATTLE_END_DELAY, SM_SCOPE_CURRENT_STATE, 0);
		return true;
	}

	if (state != ENCOUNTER_DONE && GetStateMessage(event, get_state(), SMM_TIMEOUT) != nullptr)
	{
		const unsigned int receiver = mission->StateMachineGroup::get_id();
		if (state == ENCOUNTER_SUCCESS)
		{
			on_timeout();

			StateMachineMessage done(MSG_ENCOUNTER_DONE);
			send_delayed_message(&done, 0.001f, receiver);
		}
		else
		{
			EncounterTimerMessage failed(result);
			send_delayed_message(&failed, 0.001f, receiver);
		}
		set_state(ENCOUNTER_DONE);
		return true;
	}

	if (get_trigger(event, TRIGGER_PLAYERS_BACK) != nullptr)
	{
		return true;
	}

	return false;
}

// ---- The battle's members ---------------------------------------------------

void BattleEncounter::clean_up()
{
	if (desc->pre_battle.active)
	{
		RemoveEncounterZone(desc->system->get_id(), desc->pre_battle.position, BATTLE_ALERT_RANGE);
	}
	RemoveEncounterZone(desc->system->get_id(), desc->main_position(), BATTLE_ALERT_RANGE);

	// The ships: no zone, a quick despawn, a behaviour of their own.
	const EncounterObjectList ship_list = ships->find(0, OBJECT_ALIVE, 0);
	pub::AI::SetZoneBehaviorParams params;
	params.mode = 2;
	for (EncounterObject* ship : ship_list)
	{
		NpcShip* npc = ship->npc;
		npc->set_despawn_time(24.0f);
		pub::AI::SubmitState(npc->get_id(), &params);
		if (!IsFollower(npc))
		{
			MetaBehaviorParams behavior(4, npc);
			npc->set_behavior(behavior, true);
		}
	}

	const EncounterObjectList solar_list = solars->find(-1, OBJECT_ALIVE, 0);
	for (EncounterObject* solar : solar_list)
	{
		desc->system->set_far_solar(solar->get_object(), true);
	}

	// The critical loot goes; the rest is ordinary loot now.
	const EncounterObjectList loot_list = loot->find(0, 0, 0, OBJECT_ALIVE, 0);
	for (EncounterObject* item : loot_list)
	{
		if (static_cast<EncounterLoot*>(item)->kind != PART_CRITICAL_LOOT)
		{
			pub::SpaceObj::SetInvincible(item->get_object(), false, true, 0.0f);
		}
		else
		{
			pub::SpaceObj::Destroy(item->get_object(), VANISH);
		}
	}

	on_players_changed(&get_players());
}

void BattleEncounter::on_players_changed(std::vector<MPlayer*>* players)
{
	const EncounterObjectList ship_list = ships->find(0, OBJECT_ALIVE, 0);
	for (EncounterObject* ship : ship_list)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), ship->npc->get_id(), 0);
		}
	}

	const EncounterObjectList solar_list = solars->find(-1, OBJECT_ALIVE, 0);
	for (EncounterObject* solar : solar_list)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), solar->get_object(), 0);
		}
	}

	const EncounterObjectList loot_list = loot->find(0, 0, 0, OBJECT_ALIVE, 0);
	for (EncounterObject* item : loot_list)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), item->get_object(), 0);
		}
	}

	for (MPlayer* player : *players)
	{
		const EncounterObjectList carried = loot->find(0, 0, 0, OBJECT_CARRIED, player->get_client());
		for (EncounterObject* object : carried)
		{
			const EncounterLoot* item = static_cast<const EncounterLoot*>(object);
			pub::Player::RemoveCargo(item->client, item->cargo, 1);
		}
	}
}

bool BattleEncounter::append_param(int param, FmtStr* text)
{
	return desc->append_param(param, text);
}

void BattleEncounter::on_timeout()
{
	const FmtStr* text = desc->reward_text.get_text(this);
	std::vector<MPlayer*>& players = get_players();

	for (MPlayer* player : players)
	{
		if (player->has_ship())
		{
			const Vector offset = player->get_position() - position;
			if (offset.y * offset.y + offset.z * offset.z + offset.x * offset.x < BATTLE_ALERT_RANGE * BATTLE_ALERT_RANGE)
			{
				player->set_flags(4);
				player->set_flags_timer(BATTLE_END_FLAGS_TIME);
				continue;
			}
		}
		player->set_flags(0);
	}

	pub::Player::DisplayMissionMessage(players.front()->get_client(), *text, MISSION_MESSAGE_SUCCESS, true);
}

void BattleEncounter::spawn_group(int id, BattleShipSpawner* spawner, unsigned int trigger)
{
	EncounterShipGroups& groups = spawner->groups;
	EncounterShipGroups::iterator group = groups.begin();
	while (group != groups.end() && group->get_id() != id)
	{
		++group;
	}

	// As shipped: an unknown id is not checked for.
	if (group->spawned)
	{
		return;
	}
	if (group->ends_ship_objectives)
	{
		start_main_battle();
	}
	spawn_ships(&*group, group != groups.begin());

	EncounterObjectList list = ships->find_group(group->get_id());
	add_ship_objectives(list, spawner->table);

	// The comm events of the first friendly / big / defensive ship.
	if (group->attitude > REP_NEUTRAL)
	{
		if (!friendly_spawned)
		{
			desc->spawner.start_conditions(COMM_FIRST_FRIENDLY_SPAWN, this, nullptr);
			friendly_spawned = true;
		}
	}
	else if (!big_ship_spawned || !defensive_spawned)
	{
		bool defensive = false;
		bool big = false;
		for (EncounterObject* ship : list)
		{
			const int role = static_cast<EncounterShip*>(ship)->role;
			if (role == SHIP_ROLE_DEFENSIVE)
			{
				defensive = true;
			}
			else if (role == SHIP_ROLE_BIG)
			{
				big = true;
			}
		}
		if (!big_ship_spawned && big)
		{
			desc->spawner.start_conditions(COMM_FIRST_BIG_SHIP_SPAWN, this, nullptr);
			big_ship_spawned = true;
		}
		else if (!defensive_spawned && defensive)
		{
			desc->spawner.start_conditions(COMM_FIRST_DEFENSIVE_SHIP_SPAWN, this, nullptr);
			defensive_spawned = true;
		}
	}

	// The next group that has not spawned yet: when all ships are gone, or
	// as its spawn kind says.
	EncounterShipGroups::iterator next = group + 1;
	while (next != groups.end() && next->spawned)
	{
		++next;
	}
	if (next == groups.end())
	{
		return;
	}

	ShipCountTrigger* none_left = new ShipCountTrigger(trigger, get_id(), &ships->ships, 0);
	none_left->set_object(next->get_id());
	add_state_trigger(none_left);
	switch (next->spawn_kind)
	{
	case SPAWN_AFTER_PREVIOUS:
	{
		EncounterValueMessage spawn(next->get_id());
		send_delayed_message_to_me(&spawn, static_cast<float>(next->spawn_value), SM_SCOPE_CURRENT_STATE, 0);
		break;
	}
	case SPAWN_SHIPS_LEFT:
	{
		ShipCountTrigger* left = new ShipCountTrigger(trigger, get_id(), &ships->ships, next->spawn_value);
		left->set_object(next->get_id());
		add_state_trigger(left);
		break;
	}
	}
}

void BattleEncounter::on_player_entered(unsigned int client, unsigned int system)
{
	std::map<unsigned int, MPlayer*>& players = get_player_map();
	std::map<unsigned int, MPlayer*>::iterator it = players.find(client);
	if (it != players.end() && it->second->has_ship())
	{
		desc->spawner.start_conditions(system == get_system() ? COMM_IN_SPACE_IN_SYSTEM : COMM_IN_SPACE_NOT_IN_SYSTEM,
			this, it->second);
	}
}
