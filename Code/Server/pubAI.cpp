#include <math.h>

#include <Common/AIOps.h>
#include <Common/BehaviorTypes.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjRW.h>
#include <Common/PathfindManager.h>
#include <Common/TargetManager.h>

#include "ServerInternal.h"

/*
 * pubAI.cpp
 *
 * pub::AI: the content's orders to the AI of a ship. Each function looks the
 * object up, takes its behaviour manager and hands the call on. A player's
 * ship has no AI to speak of: its directives go to the client, which flies
 * them.
 */

namespace
{
	// The OP_RTYPE values these functions answer (names invented).
	const pub::AI::OP_RTYPE OP_STATE_SET = static_cast<pub::AI::OP_RTYPE>(0);
	const pub::AI::OP_RTYPE OP_ACCEPTED = static_cast<pub::AI::OP_RTYPE>(1);
	const pub::AI::OP_RTYPE OP_BUSY = static_cast<pub::AI::OP_RTYPE>(2);		// a behaviour by name runs
	const pub::AI::OP_RTYPE OP_NO_SHIP = static_cast<pub::AI::OP_RTYPE>(4);
	const pub::AI::OP_RTYPE OP_FAILED = static_cast<pub::AI::OP_RTYPE>(5);

	// The kinds of FLPACKET_SETDIRECTIVE.
	enum DirectiveKind : unsigned int
	{
		DIRECTIVE_CANCEL = 0,
		DIRECTIVE_DELAY = 1,
		DIRECTIVE_DOCK = 2,
		DIRECTIVE_FOLLOW = 3,
		DIRECTIVE_GOTO = 4,
		DIRECTIVE_IDLE = 5,
	};

	// The behaviour a directive type is carried out with (IDirectiveInfo
	// kind 1); -1: none.
	int DirectiveBehavior(int type)
	{
		switch (type)
		{
		case 3: return 2;		// goto
		case 4: return 17;		// follow
		case 5: return 3;
		case 7: return 15;
		case 9: return 16;
		case 10: return 5;
		case 11: return 18;
		case 12: return 20;		// delay
		case 13: return 7;		// dock
		case 14: return 8;
		case 15: return 9;
		case 17: return 14;
		case 20: return 6;		// idle
		default: return -1;
		}
	}

	// The ship of a space object if it is a player's.
	const CShip* PlayerShip(IObjRW* object)
	{
		const CShip* ship = CObjectCast<CShip>(object->cobject());
		return ship != nullptr && ship->is_player() ? ship : nullptr;
	}

	// Tells the players in a formation who is in it: the leader, then the
	// followers. (At most 16 followers are read; the original walked past its
	// array for more.)
	void SendFormation(IObjRW* leader, const IObjRW* without)
	{
		IObjRW* followers[16];
		unsigned int count = static_cast<unsigned int>(leader->get_formation_follower_count());
		leader->get_formation_followers(followers, 16);
		if (count > 16)
		{
			count = 16;
		}

		std::vector<unsigned int> formation;
		if (without == nullptr || count != 0)
		{
			formation.push_back(leader->get_id());
		}
		for (unsigned int i = 0; i < count; i++)
		{
			if (without == nullptr || followers[i]->get_id() != without->get_id())
			{
				formation.push_back(followers[i]->get_id());
			}
		}

		for (unsigned int i = 0; i < count; i++)
		{
			if (const CShip* ship = PlayerShip(followers[i]))
			{
				pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_8(ship->GetOwnerPlayer(), formation);
			}
		}
		if (const CShip* ship = PlayerShip(leader))
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_8(ship->GetOwnerPlayer(), formation);
		}
	}

	// A player's ship: the directive goes to the client.
	pub::AI::OP_RTYPE SubmitPlayerDirective(unsigned int client, pub::AI::BaseOp* op)
	{
		FLPACKET_SETDIRECTIVE directive;

		switch (op->type)
		{
		case 21:
			directive.kind = DIRECTIVE_CANCEL;
			break;

		case 12:
		{
			const pub::AI::DirectiveDelayOp* delay = static_cast<const pub::AI::DirectiveDelayOp*>(op);
			directive.kind = DIRECTIVE_DELAY;
			directive.unknown0C = delay->time;
			break;
		}

		case 13:
		{
			const pub::AI::DirectiveDockOp* dock = static_cast<const pub::AI::DirectiveDockOp*>(op);
			directive.kind = DIRECTIVE_DOCK;
			directive.unknown10 = dock->target;
			directive.unknown14 = dock->directionRing;
			directive.unknown08 = dock->useIndex;
			directive.unknown18 = dock->index;
			directive.unknown1C = dock->paceObject;
			directive.unknown20 = dock->paceNearDistance;
			directive.unknown24 = dock->paceFarDistance;
			break;
		}

		case 4:
		{
			const pub::AI::DirectiveFollowOp* follow = static_cast<const pub::AI::DirectiveFollowOp*>(op);
			directive.kind = DIRECTIVE_FOLLOW;
			directive.unknown28 = follow->target;
			directive.unknown2C = follow->distance;
			directive.unknown30 = follow->offset;
			directive.unknown3C = follow->maxRange;
			break;
		}

		case 20:
			directive.kind = DIRECTIVE_IDLE;
			break;

		case 3:
		{
			const pub::AI::DirectiveGotoOp* go = static_cast<const pub::AI::DirectiveGotoOp*>(op);
			directive.kind = DIRECTIVE_GOTO;
			directive.unknown40 = go->gotoType;
			directive.unknown44 = go->position;
			directive.unknown50 = go->target;
			directive.unknown54 = go->spline.points[0];
			directive.unknown60 = go->spline.points[1];
			directive.unknown6C = go->spline.points[2];
			directive.unknown78 = go->spline.points[3];
			directive.unknown84 = go->range;
			directive.unknown88 = go->thrust;
			directive.unknown8C = go->keepMoving;
			directive.unknown8D = go->unknown59;
			directive.unknown8E = go->forceCruise;
			directive.unknown8F = go->noCruise;
			directive.unknown1C = go->paceObject;
			directive.unknown20 = go->paceNearDistance;
			directive.unknown24 = go->paceFarDistance;
			directive.unknown90 = go->noAvoidance;
			break;
		}

		default:
			return OP_FAILED;
		}

		pClient->Send_FLPACKET_SERVER_SETDIRECTIVE(client, directive);
		return OP_ACCEPTED;
	}
}

pub::AI::OP_RTYPE pub::AI::SubmitState(unsigned int ship, BaseOp* op)
{
	if ((ship & 0x3FFFFFFF) == 0)
	{
		return OP_NO_SHIP;
	}
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return OP_NO_SHIP;
	}

	// (An object without an AI answers as if there were none; the original
	// read through a null pointer.)
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return OP_NO_SHIP;
	}

	switch (op->type)
	{
	case OP_SET_PERSONALITY:
	{
		const SetPersonalityParams* params = static_cast<const SetPersonalityParams*>(op);
		manager->set_state_graph(params->stateGraph, false);
		if (params->directiveCallback != reinterpret_cast<DirectiveCallback*>(-1))
		{
			manager->set_directive_callback(params->directiveCallback);
		}
		if (params->contentCallback != reinterpret_cast<ContentCallback*>(-1))
		{
			manager->set_content_callback(params->contentCallback);
		}
		if (params->personalityValid)
		{
			manager->set_personality(params->personality);
		}
		return OP_STATE_SET;
	}

	case OP_SET_ZONE_BEHAVIOR:
	{
		const SetZoneBehaviorParams* params = static_cast<const SetZoneBehaviorParams*>(op);
		PathfindManager* pathfind = manager->pathfindManager;
		PathfindManager::UserZone zone;

		switch (params->mode)
		{
		case 0:
			zone.exclude = 0;
			break;

		case 1:
			zone.exclude = 1;
			break;

		case 2:
			pathfind->clear_user_zone();
			return OP_STATE_SET;
		}

		switch (params->zoneType)
		{
		case 0:
			zone.type = 0;
			zone.sphere.center = params->position;
			zone.sphere.radius = params->radius;
			break;

		case 1:
		{
			// The box between the two corners.
			zone.type = 1;
			const Vector center = (params->corner1 + params->corner2) * 0.5f;
			const Vector half(fabsf(params->corner1.x - center.x), fabsf(params->corner1.y - center.y),
				fabsf(params->corner1.z - center.z));
			zone.box.xform = Transform(center);
			zone.box.extent = half;
			break;
		}

		case 2:
			zone.type = 2;
			zone.object = params->object;
			zone.sphere.radius = params->radius;
			break;
		}

		pathfind->submit_user_zone(zone);
		break;
	}

	case OP_SET_FLAG:
	{
		const SetFlagParams* params = static_cast<const SetFlagParams*>(op);
		switch (params->flag)
		{
		case 0:
			manager->pathfindManager->enabled = params->value;
			break;

		case 1:
			manager->sys->set_maneuvers_enabled(params->value);
			break;
		}
		break;
	}

	default:
		break;
	}

	// As shipped: zone and flag changes answer as if there were no ship.
	return OP_NO_SHIP;
}

pub::AI::OP_RTYPE pub::AI::SubmitDirective(unsigned int ship, BaseOp* op)
{
	if ((ship & 0x3FFFFFFF) == 0)
	{
		return OP_NO_SHIP;
	}
	if (!op->validate())
	{
		return OP_FAILED;
	}

	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return OP_FAILED;
	}
	const CSimple* simple = CObjectCast<CSimple>(object->cobject());
	if (simple == nullptr || simple->objectDB == nullptr)
	{
		return OP_FAILED;
	}

	const unsigned int client = simple->GetOwnerPlayer();
	if (Players.is_valid_ship_owner(client, ship))
	{
		return SubmitPlayerDirective(client, op);
	}

	// (An object without an AI fails; the original read through a null
	// pointer.)
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return OP_FAILED;
	}

	IDirectiveInfo info;
	info.kind = 0;
	info.fireWeapons = op->fireWeapons;
	info.behavior = -1;

	switch (op->type)
	{
	case OP_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER:
	{
		// A behaviour by name.
		const DirectiveWaitForPlayerManeuverOp* wait = static_cast<const DirectiveWaitForPlayerManeuverOp*>(op);
		const int behavior = BehaviorTypes::get_behavior_id(wait->maneuver);
		if (behavior == -1)
		{
			return OP_FAILED;
		}
		info.kind = 2;
		info.behavior = behavior;
		manager->set_current_directive(info, op);
		return OP_ACCEPTED;
	}

	case OP_DIRECTIVE_CANCEL:
		manager->set_current_directive(info, op);
		return OP_ACCEPTED;

	default:
		break;
	}

	// The others wait while a behaviour by name runs.
	if (manager->get_current_directive()->kind != 0)
	{
		return OP_BUSY;
	}

	const int behavior = DirectiveBehavior(op->type);
	if (behavior == -1)
	{
		return OP_FAILED;
	}
	info.kind = 1;
	info.behavior = behavior;
	return manager->set_current_directive(info, op) ? OP_ACCEPTED : OP_FAILED;
}

FORMATION_RTYPE pub::AI::update_formation_state(unsigned int ship, unsigned int leader, const Vector& offset)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return static_cast<FORMATION_RTYPE>(-3);
	}

	IObjRW* oldLeader = nullptr;
	object->get_formation_leader(oldLeader);
	IObjRW* newLeader = GetObjRW(leader);

	if (!pub::SinglePlayer())
	{
		if (newLeader == oldLeader)
		{
			return static_cast<FORMATION_RTYPE>(0);
		}

		// The players of the old formation get it without the ship.
		if (oldLeader != nullptr)
		{
			SendFormation(oldLeader, object);
		}
	}

	if (oldLeader != nullptr && oldLeader->get_id() != object->get_id())
	{
		oldLeader->remove_formation_follower(object);
	}

	object->set_formation_leader(newLeader);
	object->set_formation_offset(offset);
	if (newLeader != nullptr && newLeader != object)
	{
		newLeader->add_formation_follower(object);
	}

	// The players of the new formation get it.
	if (!pub::SinglePlayer() && newLeader != nullptr)
	{
		SendFormation(newLeader, nullptr);
	}

	return static_cast<FORMATION_RTYPE>(0);
}

void pub::AI::refresh_state_graph(unsigned int ship)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager != nullptr)
	{
		manager->refresh_state_graph();
	}
}

pub::AI::OP_RTYPE pub::AI::set_directive_priority(unsigned int ship, DirectivePriority priority)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return OP_FAILED;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return OP_FAILED;
	}
	return manager->set_directive_priority(priority);
}

int pub::AI::get_behavior_id(unsigned int ship)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return -1;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return -1;
	}
	return manager->behaviorID;
}

int pub::AI::get_state_graph_id(unsigned int ship)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return -1;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr || manager->stateGraph == nullptr)
	{
		return -1;
	}
	return manager->stateGraph->id;
}

bool pub::AI::get_personality(unsigned int ship, Personality& personality)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return false;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return false;
	}
	manager->get_personality(personality);
	return true;
}

bool pub::AI::enable_maneuver(unsigned int ship, int maneuver, bool enable)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return false;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return false;
	}
	manager->enable_maneuver(maneuver, enable);
	return true;
}

bool pub::AI::enable_all_maneuvers(unsigned int ship)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return false;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return false;
	}
	return manager->enable_all_maneuvers();
}

bool pub::AI::lock_maneuvers(unsigned int ship, bool lock)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return false;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return false;
	}
	manager->lock_maneuvers(lock);
	return true;
}

pub::AI::ScanResponse pub::AI::get_scan_response(unsigned int scanner, unsigned int ship, unsigned int unknown)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return static_cast<ScanResponse>(0);
	}

	// A player's ship: the player is told and answers.
	const CSimple* simple = CObjectCast<CSimple>(object->cobject());
	const unsigned int client = simple != nullptr ? simple->GetOwnerPlayer() : 0;
	if (Players.is_valid_ship_owner(client, ship))
	{
		pClient->Send_FLPACKET_SERVER_SCANNOTIFY(client, scanner, unknown);
		return static_cast<ScanResponse>(3);
	}

	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr)
	{
		return static_cast<ScanResponse>(0);
	}
	return manager->get_scan_response(scanner);
}

int pub::AI::submit_forced_target(unsigned int ship, unsigned int target)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return 0;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr || manager->sys == nullptr)
	{
		return 0;
	}
	return manager->sys->get_target_manager().submit_forced_target(target);
}

int pub::AI::remove_forced_target(unsigned int ship, unsigned int target)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return 0;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr || manager->sys == nullptr)
	{
		return 0;
	}
	return manager->sys->get_target_manager().remove_forced_target(target);
}

bool pub::AI::set_player_enemy_clamp(unsigned int ship, int min, int max)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return false;
	}
	IBehaviorManager* manager = GetBehaviorManager(object);
	if (manager == nullptr || manager->sys == nullptr)
	{
		return false;
	}
	manager->sys->get_target_manager().set_player_enemy_clamp(min, max);
	return true;
}
