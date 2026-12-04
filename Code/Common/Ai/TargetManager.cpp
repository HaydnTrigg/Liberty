#include <float.h>
#include <stdlib.h>
#include <string.h>

#include <x86math/3dMath.h>

#include <Common/AIOps.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Geometry.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjDB.h>
#include <Common/IObjRW.h>
#include <Common/MetaList.h>
#include <Common/PathfindManager.h>
#include <Common/Personality.h>
#include <Common/Reputation.h>
#include <Common/SubObjectID.h>
#include <Common/TargetManager.h>
#include <Common/Universe.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"

/*
 * TargetManager.cpp
 *
 * An AI pilot's targeting (PilotState::targets): choose_target scans the
 * ships around (the surroundings' list) on IBehaviorManager::update's timer
 * and sets the ship's target from the personality's attack order; set_mode
 * tells the content callback whether the pilot is in combat. The server can
 * force targets on it and clamp the number of attackers of a player.
 *
 * The unit also exports Common's instantiation of
 * OwnerList<pub::SpaceObj::CargoDesc> (Content.dll imports it).
 */

namespace pub
{
	namespace SpaceObj
	{
		struct CargoDesc;
	}
}

// CargoDesc is not complete here (Server.dll's pub.h defines it, a plain
// struct): the list frees the descriptions with the global operator delete,
// the counterpart of the plain new they are made with.
template <>
void OwnerList<pub::SpaceObj::CargoDesc>::free()
{
	MetaNode<pub::SpaceObj::CargoDesc>* node = nullptr;
	while (traverse(node, true))
	{
		::operator delete(node->data);
		node->data = nullptr;
	}
	MetaList<pub::SpaceObj::CargoDesc>::free();
}

template class COMMON_DEC OwnerList<pub::SpaceObj::CargoDesc>;

namespace
{
	// How long the pilot keeps from targeting after it drifted out of its
	// combat area.
	const float COMBAT_DRIFT_TIME = 10.0f;

	// The zone levels of ZoneDensity::get_level: the first row the zone's
	// levels do not exceed is its level, 3 beyond the third.
	const int DENSITY_LEVELS[3][3] =
	{
		{ 0, 0, 0 },
		{ 1, 0, 0 },
		{ 2, 1, 1 }
	};

	// The object types of each attack_order type (11 ANYTHING, 12 the end).
	const unsigned int ATTACK_TYPE_MASKS[13] =
	{
		0x10000, 0x20000, 0x100000, 0x40000, 0x80000, 0x200000, 0x80, 0x40, 0x1000, 0x2000, 0xCD3F, 0xFFFFFFFF, 0
	};

	// The attack_order type that ends the list.
	const int ATTACK_ORDER_END = 12;

	// set_player_enemy_clamp's values, shared by every pilot: pick_target
	// prefers a player with fewer attackers than the first and drops one with
	// more than the second.
	int player_enemy_clamp_min = 2;
	int player_enemy_clamp_max = 2;

	// The number of entries of the job's attack order.
	int count_attack_orders(const pub::AI::Personality& personality)
	{
		int orders = 0;
		while (personality.job.attack_order[orders].type != ATTACK_ORDER_END)
		{
			orders++;
		}
		return orders;
	}
}

// The zone properties of a point as three levels (get_zone_density): object
// density (properties 1 / 2 / 4 give 1 / 2 / 3), danger (8 / 0x10 / 0x20),
// property 0x8000 (1).
struct TargetManager::ZoneDensity
{
	ZoneDensity()
	{
		clear();
	}

	void clear()
	{
		for (int i = 0; i < 3; i++)
		{
			levels[i] = 0;
		}
	}

	// What job.field_targeting is compared with.
	int get_level() const
	{
		for (int level = 0; level < 3; level++)
		{
			bool fits = true;
			for (int i = 0; i < 3; i++)
			{
				if (levels[i] > DENSITY_LEVELS[level][i])
				{
					fits = false;
				}
			}
			if (fits)
			{
				return level;
			}
		}
		return 3;
	}

	int levels[3];
};

TargetManager::TargetManager()
{
	subtarget = SUBOBJ_ID_NONE;
}

IObjRW* TargetManager::get_target()
{
	IObjRW* target = nullptr;
	state->ship.get()->get_target(target);
	return target;
}

unsigned short TargetManager::get_subtarget()
{
	unsigned short id = SUBOBJ_ID_NONE;
	state->ship.get()->get_subtarget(id);
	return id;
}

bool TargetManager::init(PilotState* s)
{
	if (!s || !s->ship.get())
	{
		return false;
	}
	state = s;
	mode = 2;
	forcedTargetCount = 0;
	threat = 0.5f;
	combat_position.zero();
	drift_time = 0.0f;
	drifting = false;
	return true;
}

// The system's zones at the object (a sphere of 20).
bool TargetManager::get_zone_density(const IObjRW* obj, ZoneDensity& density)
{
	const Universe::ISystem* system = state->db->get_system();
	const unsigned long properties = system->get_zone_properties(Geometry::Sphere(obj->get_position(), 20.0f));
	if (properties & 0x40000)
	{
		return false;
	}

	density.clear();
	if (properties & 1)
	{
		density.levels[0] = 1;
	}
	if (properties & 2)
	{
		density.levels[0] = 2;
	}
	if (properties & 4)
	{
		density.levels[0] = 3;
	}
	if (properties & 8)
	{
		density.levels[1] = 1;
	}
	if (properties & 0x10)
	{
		density.levels[1] = 2;
	}
	if (properties & 0x20)
	{
		density.levels[1] = 3;
	}
	if (properties & 0x8000)
	{
		density.levels[2] = 1;
	}
	return true;
}

bool TargetManager::in_field_range(const IObjRW* obj, const int& field_targeting)
{
	ZoneDensity density;
	if (!get_zone_density(obj, density))
	{
		return false;
	}
	return density.get_level() <= field_targeting;
}

void TargetManager::set_db(IObjDB*)
{
}

// The time without targets after a drift.
void TargetManager::update(float dt)
{
	if (drifting)
	{
		drift_time += dt;
		if (drift_time > COMBAT_DRIFT_TIME)
		{
			drift_time = 0.0f;
			combat_position.zero();
			drifting = false;
		}
	}
}

void TargetManager::choose_target()
{
	PathfindManager* pathfind = state->manager->pathfindManager;

	counts.clear();

	// A follower waits for its leader's choice; a directed behaviour (not idle
	// or delay) that does not fire leaves the targets alone.
	IObjRW* leader = state->formation.get_formation_leader();
	IObjRW* leader_target = nullptr;
	bool follower = false;
	if (leader && leader != state->ship.get())
	{
		if (state->formation.leader_holds_fire)
		{
			set_target(nullptr, SUBOBJ_ID_NONE);
			return;
		}
		follower = true;
		leader->get_target(leader_target);
		if (state->personality.job.wait_for_leader_target && !leader_target)
		{
			return;
		}
	}
	else
	{
		const IDirectiveInfo* directive = state->manager->get_current_directive();
		const bool no_fire = directive->kind == 1 && directive->fireWeapons == 0;
		const int behavior = directive->behavior;
		if (behavior != 20 && behavior != 6 && no_fire)
		{
			return;
		}
	}

	if (drifting)
	{
		return;
	}

	// Too far from where the fight began: no targets for a while.
	const Vector pos = state->ship.get()->get_position();
	if (mode == 0 && fast_length(combat_position - pos) >= state->personality.job.combat_drift_distance)
	{
		if (pub::AI::ContentCallback* callback = state->manager->contentCallback)
		{
			callback->combat_drift_event();
		}
		drifting = true;
		set_mode(2);
		set_target(nullptr, SUBOBJ_ID_NONE);
		return;
	}

	const bool field_check = in_field_range(state->info.ship, state->personality.job.field_targeting);

	// With an enemy (not merely a hostile) in range only the enemies count.
	float limit = Reputation::HOSTILE_REPUTATION;
	std::vector<ShipInfo>& ships = state->surroundings.get_ships();
	for (ShipInfo& ship : ships)
	{
		float mine, theirs;
		ship.get_attitude(mine, theirs);
		if (mine <= Reputation::HOSTILE_REPUTATION)
		{
			counts.hostile++;
			if (mine <= Reputation::MIN_REPUTATION)
			{
				counts.enemies++;
				if (fast_length(ship.get_transform().translation - pos) < state->personality.get_range_threshold_value())
				{
					limit = Reputation::MIN_REPUTATION;
				}
			}
		}
	}

	const float ratio = state->personality.get_toughness_ratio(state->personality.job.scene_toughness_threshold);
	threat = get_threat();
	if (threat != 0.0f && threat > ratio)
	{
		set_mode(1);
		return;
	}

	Vector dir;
	const bool anywhere = pathfind->get_user_zone_direction(dir) == 0;

	int count = 0;
	ShipInfo* candidates[16];
	for (ShipInfo& ship : ships)
	{
		if (ship.is_player())
		{
			if (CShip* cship = CShip::cast(const_cast<CObject*>(ship.ship->cobject())))
			{
				counts.player_attackers = cship->get_targeted_enemy_count();
			}
		}

		// The forced targets are candidates whatever they are.
		for (int i = 0; i < forcedTargetCount; i++)
		{
			if (ship.ship->get_id() == forcedTargets[i] && count < 16)
			{
				candidates[count++] = &ship;
			}
		}

		if (ship.get_type() & 0xFDFF)
		{
			float hit_pts = 1.0f;
			ship.ship->get_status(hit_pts);
			if (hit_pts == 0.0f)
			{
				continue;
			}
		}

		if (!state->personality.job.allow_player_targeting && ship.is_player())
		{
			continue;
		}
		if (!(ship.get_my_attitude() <= limit))
		{
			continue;
		}
		if (!(fast_length(ship.ship->get_transform().translation - pos) < state->personality.get_range_threshold_value()))
		{
			continue;
		}
		if (leader && leader != state->ship.get())
		{
			const Vector d = ship.ship->get_transform().translation - leader->get_position();
			if (fast_length(d) > state->personality.job.maximum_leader_target_distance)
			{
				continue;
			}
		}
		if (field_check && !in_field_range(ship.ship, state->personality.job.field_targeting))
		{
			continue;
		}
		if (anywhere || pathfind->in_user_zone(ship.get_center(), ship.get_radius()))
		{
			if (count < 16)
			{
				candidates[count++] = &ship;
			}
		}
	}

	counts.candidates = count;
	unsigned int attack_weapons = 15;
	if (count > 0)
	{
		if (ShipInfo* chosen = pick_target(candidates, count, get_target(), attack_weapons))
		{
			if (chosen->is_player())
			{
				counts.target_is_player = true;
			}
			weapons = attack_weapons;
			set_target(chosen->ship, SUBOBJ_ID_NONE);
			set_mode(0);

			if (state->personality.job.force_attack_formation)
			{
				if (follower)
				{
					// The leader's target.
					if (leader_target != get_target())
					{
						set_target(leader_target, SUBOBJ_ID_NONE);
					}
				}
				else
				{
					// The formation attacks the chosen one.
					IObjRW* followers[32];
					CShip* self = CShip::cast(const_cast<CObject*>(state->ship.get()->cobject()));
					const unsigned int n = self->get_formation_followers(followers, 32);
					for (unsigned int i = 0; i < n; i++)
					{
						if (followers[i] && !followers[i]->is_player())
						{
							followers[i]->set_target(chosen->ship, SUBOBJ_ID_NONE, -1);
						}
					}
				}
			}
			return;
		}
	}

	set_target(nullptr, SUBOBJ_ID_NONE);
	set_mode(2);
}

// 0 attacking, 1 the scene is too hostile, 2 no target; the content callback
// hears every change.
void TargetManager::set_mode(int new_mode)
{
	if (mode == new_mode)
	{
		return;
	}

	mode = new_mode;
	pub::AI::ContentCallback* callback = state->manager->contentCallback;
	switch (new_mode)
	{
	case 0:
		if (callback)
		{
			unsigned int target_id = 0;
			if (IObjRW* target = get_target())
			{
				target_id = target->get_id();
			}
			callback->combat_state_notification(static_cast<pub::AI::ContentCallback::CSNType>(0), state->ship.get()->get_id(),
				target_id);
		}
		combat_position = state->info.get_transform().translation;
		break;

	case 1:
		if (callback)
		{
			callback->combat_state_notification(static_cast<pub::AI::ContentCallback::CSNType>(2), state->ship.get()->get_id(), 0);
		}
		break;

	case 2:
		if (callback)
		{
			callback->combat_state_notification(static_cast<pub::AI::ContentCallback::CSNType>(4), state->ship.get()->get_id(), 0);
		}
		break;
	}
}

// The toughness of the hostile ships around against all (the ship's own
// counts as friendly).
float TargetManager::get_threat()
{
	float hostile = 0.0f;
	float friendly = static_cast<float>(state->ship.get()->get_toughness());

	for (ShipInfo& ship : state->surroundings.get_ships())
	{
		if (ship.get_type() & 0x7F8110)
		{
			if (ship.get_their_attitude() <= Reputation::HOSTILE_REPUTATION ||
				ship.get_my_attitude() <= Reputation::HOSTILE_REPUTATION)
			{
				hostile += static_cast<float>(ship.ship->get_toughness());
			}
			else if (ship.get_their_attitude() >= Reputation::FRIENDLY_REPUTATION)
			{
				friendly += static_cast<float>(ship.ship->get_toughness());
			}
		}
	}

	const float total = friendly + hostile;
	if (total > 0.01f)
	{
		return hostile / total;
	}
	return 0.0f;
}

bool TargetManager::in_attack_order(ShipInfo* info)
{
	const int orders = count_attack_orders(state->personality);
	for (int i = 0; i < orders; i++)
	{
		if (info->get_type() & ATTACK_TYPE_MASKS[state->personality.job.attack_order[i].type])
		{
			return true;
		}
	}
	return false;
}

void TargetManager::set_player_enemy_clamp(int min, int max)
{
	player_enemy_clamp_min = min;
	player_enemy_clamp_max = max;
}

// The candidates of the first attack_order entry that has any in range
// ('target_weapons' its weapons); of those a player with few attackers
// first, then the current target, else one at random.
ShipInfo* TargetManager::pick_target(ShipInfo** candidates, int count, IObjRW* current, unsigned int& target_weapons)
{
	int n = 0;
	target_weapons = 15;

	const int orders = count_attack_orders(state->personality);
	ShipInfo* matches[16];
	for (int i = 0; i < orders && n == 0; i++)
	{
		const pub::AI::Personality::JobStruct::AttackOrder& order = state->personality.job.attack_order[i];
		const unsigned int types = ATTACK_TYPE_MASKS[order.type];
		for (int j = 0; j < count; j++)
		{
			ShipInfo* candidate = candidates[j];
			bool match = (candidate->get_type() & types) != 0;
			if (candidate->ship->is_player())
			{
				match = (types & 0x30000) != 0;
			}
			if (match && fast_length(candidate->get_center() - state->ship.get()->get_position()) <= order.distance)
			{
				matches[n++] = candidate;
				target_weapons = order.weapons;
			}
		}
	}

	int pick = -1;
	for (int k = 0; k < n; k++)
	{
		if (!matches[k]->is_player())
		{
			continue;
		}
		CShip* ship = CShip::cast(const_cast<CObject*>(matches[k]->ship->cobject()));
		if (!ship)
		{
			continue;
		}
		const int attackers = ship->get_targeted_enemy_count();
		if (attackers > player_enemy_clamp_max)
		{
			if (n > 1)
			{
				// The candidate moved into its place is looked at next.
				memmove(&matches[k], &matches[k + 1], (n - (k + 1)) * sizeof(ShipInfo*));
				n--;
				k--;
				counts.player_dropped = true;
				continue;
			}
			else
			{
				counts.player_crowded = true;
			}
		}
		if (attackers < player_enemy_clamp_min)
		{
			pick = k;
			break;
		}
	}

	if (n > 0)
	{
		int r = rand() * n / 0x8000;
		if (pick != -1)
		{
			r = pick;
		}
		else if (current)
		{
			for (int k = 0; k < n; k++)
			{
				if (matches[k]->ship == current)
				{
					r = k;
					break;
				}
			}
		}
		return matches[r];
	}
	return nullptr;
}

bool TargetManager::set_target(IObjRW* target, unsigned short subtarget_id)
{
	IObjRW* current = get_target();
	if (current != target)
	{
		if (!current || !target || current->get_id() != target->get_id())
		{
			state->ship.get()->set_target(target, subtarget_id, -1);
		}
		return true;
	}
	return false;
}

// Of the target's guns (CEGun, type 0x80) that face the ship, the nearest
// one. Answers true so enumerate_subtargets goes on to the next piece.
bool TargetManager::equipment(unsigned short id, unsigned int type)
{
	float distance = FLT_MAX;
	if (type == 0x80)
	{
		IObjRW* target = get_target();
		const Vector& center = state->info.get_center();
		Vector position(0.0f, 0.0f, 0.0f);
		target->get_sub_obj_center_of_mass(id, position);
		const Vector target_center = TurnHelper::get_center(target);
		if (TurnHelper::clamped_dot(position - target_center, target_center - center) < 0.0f)
		{
			distance = (target_center - state->info.get_center()).magnitude_squared();
		}
	}

	if (distance < subtarget_distance)
	{
		subtarget_distance = distance;
		subtarget = id;
	}
	return true;
}

bool TargetManager::collision_group(unsigned short, unsigned int)
{
	return false;
}

// 1 while the scene is less hostile than the pilot's loot_flee_threshold,
// else 0.
pub::AI::ScanResponse TargetManager::get_scan_response(unsigned int)
{
	state->surroundings.invalidate();
	if (get_threat() >= state->personality.get_toughness_ratio(state->personality.job.loot_flee_threshold))
	{
		return static_cast<pub::AI::ScanResponse>(0);
	}
	return static_cast<pub::AI::ScanResponse>(1);
}

// A target is forced once, up to eight.
int TargetManager::submit_forced_target(unsigned int target)
{
	if (forcedTargetCount >= 8)
	{
		return 0;
	}
	for (int i = 0; i < forcedTargetCount; i++)
	{
		if (forcedTargets[i] == target)
		{
			return 0;
		}
	}
	forcedTargets[forcedTargetCount++] = target;
	return 1;
}

// The targets after it move down.
int TargetManager::remove_forced_target(unsigned int target)
{
	for (int i = 0; i < forcedTargetCount; i++)
	{
		if (forcedTargets[i] == target)
		{
			for (int j = i; j < forcedTargetCount - 1; j++)
			{
				forcedTargets[j] = forcedTargets[j + 1];
			}
			forcedTargetCount--;
			return 1;
		}
	}
	return 0;
}
