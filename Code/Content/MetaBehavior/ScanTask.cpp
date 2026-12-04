#include <math.h>
#include <stdlib.h>

#include <Common/ObjectType.h>

#include "MetaBehavior/MetaBehavior.h"

/*
 * ScanTask.cpp
 *
 * The cargo scan of a patrol (PatrolBehavior): the factions with
 * "scan_for_cargo" goods scan the ships they meet and make them drop those
 * goods. The comm manager says the lines of each step (GcsScanEvent).
 */

namespace
{
	// The time before the scanner goes for the next loot of the dropped
	// cargo.
	const float SCAN_LOOT_DELAY = 3.1f;

	// How long a player has to answer.
	const float SCAN_RESPONSE_TIME = 20.0f;

	// The part of its hold at which the scanner stops collecting and shoots
	// the loot.
	const float SCAN_CARGO_FULL = 0.7f;

	// The range of the attack directive.
	const float ATTACK_RANGE = -1.0f;
}

ScanTask::ScanTask(const ScanTask& other) : BehaviorTask(other), directives(other.directives), state(other.state),
	scan_range(other.scan_range), cargo_count(other.cargo_count), target(other.target), scanner(other.scanner),
	good(other.good), cargo(other.cargo), elapsed(other.elapsed), unknown54(other.unknown54),
	scan_chance(other.scan_chance), timer(-1.0f), enabled(other.enabled), announce(other.announce)
{
	// As shipped: the ships looked at and the loot are not copied. (The timer
	// was not initialised.)
}

ScanTask::~ScanTask()
{
	release_target();
}

BehaviorTask* ScanTask::clone() const
{
	return new ScanTask(*this);
}

int ScanTask::get_status()
{
	switch (state)
	{
	case 0:
		return 2;

	case 1:
		return 0;
	}
	return 1;
}

void ScanTask::set_enabled(bool enabled)
{
	this->enabled = enabled;
}

void ScanTask::cancel()
{
	release_target();
	loot.clear();
	directives.release_all();
	if (state)
	{
		state = 1;
	}
	timer = -1.0f;
}

bool ScanTask::check_target_lost()
{
	NpcDirectives* ship = owner->get_system()->find_ship(target);
	if (ship == nullptr || ship->in_trade_lane())
	{
		cancel();
		return true;
	}
	return false;
}

// The scan is on for an owner whose faction scans for cargo and whose
// scanner reaches beyond 500 (the scan range is 500 then).
void ScanTask::set_owner(NpcShip* owner)
{
	if (owner == nullptr)
	{
		cancel();
	}

	this->owner = owner;
	if (owner == nullptr)
	{
		state = 0;
		return;
	}

	FactionProps* props = FindFactionProps(owner->rep->get_affiliation());
	int radar;
	if (!props->scan.cargo.empty() && !pub::SpaceObj::GetScannerRange(owner->get_id(), radar, scan_range) &&
		scan_range > 500)
	{
		scan_range = 500;
		announce = props->scan.announce;

		pub::AI::Personality* personality = owner->get_personality();
		if (personality->job.scan_chance != pub::AI::Personality::SCAN_CHANCE_DEFAULT)
		{
			scan_chance = personality->job.scan_chance;
		}
		else
		{
			scan_chance = props->scan.chance;
		}

		if (!state)
		{
			state = 1;
		}
	}
	else
	{
		if (state)
		{
			cancel();
		}
		state = 0;
	}
}

// A ship near the owner (its group's leader) that is not being scanned, not
// of the owner's group and not looked at before, with an attitude between
// hostile and friendly (towards the players of an unlawful faction: up to
// neutral), picked by the scan chance. The ships of each group looked at are
// remembered.
bool ScanTask::find_target()
{
	if (g_scan_clamp)
	{
		return false;
	}

	unsigned int count = 0;
	SystemInfo* system = owner->get_system();
	unsigned int ships[16];

	pub::System::ScanObjects(system->get_id(), ships, 16, owner->get_position(), 2500.0f, OBJ_SHIPS, count);
	for (unsigned int i = 0; i < count; i++)
	{
		unsigned int ship = ships[i];
		if (checked.contains(ship) || owner->get_id() == ship)
		{
			continue;
		}

		NpcDirectives* npc = system->find_ship(ship);
		if (npc == nullptr)
		{
			continue;
		}

		std::vector<NpcDirectives*> group;
		CollectFollowers(group, npc->leader);
		if (group.empty())
		{
			group.push_back(npc);
		}

		npc = group[0];
		if (npc->being_scanned || npc->in_trade_lane())
		{
			continue;
		}

		ship = npc->id;
		for (NpcDirectives* member : group)
		{
			checked.insert(member->id);
		}

		int rep;
		if (pub::SpaceObj::GetRep(ship, rep))
		{
			continue;
		}

		float attitude;
		pub::Reputation::GetAttitude(owner->rep->get_rep(), rep, attitude);

		float min = REP_HOSTILE;
		float max = REP_FRIENDLY;
		if (FindPlayerByShip(ship) != nullptr)
		{
			max = FindFactionProps(owner->rep->get_affiliation())->legality == 2 ? ATTITUDE_NEUTRAL_MAX : REP_FRIEND_MAXIMUM;
		}

		if (attitude >= min && attitude <= max && RandomChance(scan_chance))
		{
			npc->being_scanned = true;
			target = npc->get_id();
			break;
		}
	}

	return target != 0;
}

// Pulls the loot in with the tractor beam.
void ScanTask::follow(unsigned int ship, DirectiveList& directives)
{
	COMPTR<NpcTractorBeamDirective> tractor;
	NewDirective(NPC_DIRECTIVE_TRACTOR_BEAM, tractor, 0);
	tractor->set_target(ship, false);
	directives.add(tractor);
}

// Shoots it (a go-to with it as the forced target).
void ScanTask::attack(unsigned int ship, DirectiveList& directives)
{
	COMPTR<NpcGotoDirective> go;
	NewDirective(NPC_DIRECTIVE_GOTO_SHIP, go, 0);
	go->set_target(ship, 50.0f, ATTACK_RANGE);
	directives.add(go);
	pub::AI::submit_forced_target(owner->get_id(), ship);
}

// The scan's events: the heartbeat runs it, the others tell how the target
// and the loot of its cargo fare.
int ScanTask::handle_event(int event, const void* data)
{
	switch (event)
	{
	case CONTROLLER_MSG_COMM_COMPLETE:
	{
		// The announcement (5) or the player's question (7) was said.
		const CommCompleteMessage* comm = static_cast<const CommCompleteMessage*>(data);
		if (comm->arg1 == scanner && comm->arg2 == target)
		{
			if (state == 7)
			{
				pub::AI::get_scan_response(owner->id, target, good);
				state = 8;
			}
			else if (state == 5)
			{
				state = 4;
			}
		}
		break;
	}

	case CONTROLLER_MSG_HEARTBEAT:
	{
		bool stop = true;
		for (;;)
		{
			switch (state)
			{
			case 1:
				if (!enabled)
				{
					break;
				}

				// The owner's own group is never scanned.
				if (checked.empty())
				{
					std::vector<NpcDirectives*> group;
					CollectFollowers(group, owner->leader);
					for (NpcDirectives* member : group)
					{
						checked.insert(member->id);
					}
				}

				if (find_target())
				{
					state = 2;
					stop = false;

					COMPTR<NpcTrailDirective> trail;
					NewDirective(NPC_DIRECTIVE_TRAIL, trail, 1);
					trail->set_target(target, static_cast<float>(scan_range));
					directives.add(trail);
					continue;
				}
				stop = true;
				break;

			case 2:
			case 4:
			{
				// Near enough to announce (2) or to scan (4).
				Vector position;
				Matrix orientation;
				pub::SpaceObj::GetLocation(target, position, orientation);

				Vector delta = owner->get_position() - position;
				float distance = static_cast<float>(sqrt(delta.y * delta.y + delta.z * delta.z + delta.x * delta.x));
				if (distance < scan_range)
				{
					state = state == 2 ? 3 : 6;
					stop = false;
					continue;
				}
				stop = true;
				break;
			}

			case 3:
				if (!announce)
				{
					state = 4;
					stop = false;
					continue;
				}
				send_scan_event(17, 0, 0, 1);
				state = 5;
				stop = true;
				break;

			case 6:
			{
				if (check_target_lost())
				{
					stop = true;
					break;
				}

				pub::SpaceObj::EQScanInfo info;
				info.target = target;
				info.type = 1;
				info.activate = true;
				pub::SpaceObj::ActivateEquipment(owner->get_id(), &info);

				// The cargo of the highest level the faction looks for, the
				// one that takes the most room of that level.
				FactionProps* props = FindFactionProps(owner->rep->get_affiliation());
				cargo = nullptr;
				int level = 0;
				float space = -1.0f;
				for (const ScanCargo& wanted : props->scan.cargo)
				{
					EquipDesc* desc = info.cargo.traverse_equipment_type(wanted.archetype, nullptr);
					if (desc != nullptr)
					{
						float occupied = desc->get_cargo_space_occupied();
						if (wanted.level > level || (wanted.level == level && occupied > space))
						{
							space = occupied;
							level = wanted.level;
							cargo = desc;
						}
					}
				}

				if (cargo == nullptr)
				{
					if (announce)
					{
						send_scan_event(18, 0, 0, 1);
					}
					cancel();
					stop = true;
					break;
				}

				pub::TranslateArchToGood(cargo->get_arch_id(), good);
				cargo_count = cargo->get_count();

				if (FindPlayerByShip(target) == nullptr)
				{
					// An NPC answers at once: 0 it drops the cargo, 1 / 2 it
					// refuses.
					int response = 3;
					if (!cargo->temporary)
					{
						GcsScanEvent found(owner->get_system(), 19, owner->get_id());
						found.target = target;
						found.good = good;
						scanner = owner->get_id();
						GcsManager::instance.handle(&found);
						response = pub::AI::get_scan_response(owner->get_id(), target, good);
					}

					// Any other response (a temporary cargo) ends the scan as
					// if nothing was found (shipped: scanned again, forever).
					stop = false;
					if (response == 0)
					{
						pub::SpaceObj::JettisonEquipment(target, cargo->get_id(), cargo_count);
						state = 10;
					}
					else if (response > 0 && response <= 2)
					{
						send_scan_event(21, 0, 0, response);
						state = 13;
					}
					else
					{
						if (announce)
						{
							send_scan_event(18, 0, 0, 1);
						}
						cancel();
						stop = true;
					}
				}
				else if (cargo->temporary)
				{
					state = 13;
				}
				else
				{
					// A player is asked and has SCAN_RESPONSE_TIME to drop it.
					elapsed = 0.0f;
					GcsScanEvent found(owner->get_system(), 19, owner->get_id());
					found.target = target;
					found.good = good;
					scanner = owner->get_id();
					GcsManager::instance.handle(&found);
					state = 7;
					stop = true;
				}
				break;
			}

			case 8:
				elapsed += *static_cast<const float*>(data);
				if (static_cast<int>(elapsed) >= SCAN_RESPONSE_TIME)
				{
					state = 13;
					stop = false;
					continue;
				}
				stop = true;
				break;

			case 10:
				if (check_target_lost())
				{
					stop = true;
					break;
				}
				send_scan_event(20, 0, 0, 1);
				state = 11;
				stop = true;
				break;

			case 11:
			case 12:
				if (timer > 0.0f)
				{
					timer -= *static_cast<const float*>(data);
					if (timer <= 0.0f)
					{
						timer = -1.0f;
						if (!loot.empty())
						{
							if (state == 11)
							{
								follow(loot[0], directives);
							}
							else
							{
								attack(loot[0], directives);
							}
						}
					}
				}
				break;

			case 13:
				if (check_target_lost())
				{
					stop = true;
					break;
				}
				send_scan_event(22, 0, 0, 1);
				SetShipAttitude(owner->get_system(), owner->get_id(), target, true, true, REP_HOSTILE_MAXIMUM);
				cancel();
				stop = true;
				break;
			}

			if (stop)
			{
				break;
			}
		}
		break;
	}

	case CONTROLLER_MSG_JETTISON:
	{
		// The player dropped what was asked for.
		if (state == 1 || state == 0 || check_target_lost())
		{
			break;
		}

		const JettisonMessage* jettison = static_cast<const JettisonMessage*>(data);
		if (target && jettison->ship == target && FindPlayerByShip(target) != nullptr && good == jettison->good &&
			jettison->count == static_cast<unsigned int>(cargo_count))
		{
			state = 10;
			handle_event(CONTROLLER_MSG_HEARTBEAT, nullptr);
		}
		break;
	}

	case CONTENT_MSG_COMBAT_STATE:
	{
		// The owner is engaged during the scan.
		const CombatStateMessage* combat = static_cast<const CombatStateMessage*>(data);
		if (combat->sender == owner->id && combat->type == 0 && state >= 2 && state <= 7)
		{
			cancel();
		}
		break;
	}

	case CONTROLLER_MSG_SYSTEM_EXIT:
		if (state != 1 && state != 0)
		{
			const SystemExitMessage* exit = static_cast<const SystemExitMessage*>(data);
			MPlayer* player = FindPlayer(exit->client);
			if (player != nullptr && player->ship != nullptr && player->get_ship_id() == target)
			{
				cancel();
			}
		}
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
	{
		if (state == 1 || state == 0)
		{
			break;
		}

		const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);
		if (destroyed->object == target)
		{
			cancel();
		}
		else if (loot.contains(destroyed->object))
		{
			// A loot of the cargo was destroyed: the next one, and the
			// killer turns hostile.
			loot.remove(destroyed->object);
			if (loot.empty())
			{
				cancel();
			}
			else if ((state == 11 || state == 12) && timer < 0.0f)
			{
				timer = SCAN_LOOT_DELAY;
			}

			if (destroyed->killer && !IsInGroup(owner, destroyed->killer))
			{
				int type = static_cast<int>(destroyed->type);
				if (type >= 0 && type <= 2)
				{
					send_scan_event(24, destroyed->killer, 0, 1);
				}
				SetShipAttitude(owner->get_system(), owner->get_id(), destroyed->killer, true, true, REP_HOSTILE_MAXIMUM);
			}
		}
		break;
	}

	case CONTROLLER_MSG_TRACTORED:
	{
		// A loot of the cargo was pulled in: by the owner (its hold fills
		// up), or by another ship, which turns hostile.
		const TractoredMessage* tractored = static_cast<const TractoredMessage*>(data);
		if ((state != 11 && state != 12) || !loot.contains(tractored->loot))
		{
			break;
		}

		if (tractored->ship == owner->id)
		{
			// In float, as for a new loot (shipped: an integer division).
			if (state == 11 &&
				static_cast<float>(owner->get_cargo_occupied()) / owner->get_cargo_hold_size() > SCAN_CARGO_FULL)
			{
				state = 12;
			}
			break;
		}

		if (!IsInGroup(owner, tractored->ship))
		{
			send_scan_event(24, tractored->ship, 0, 1);
			SetShipAttitude(owner->get_system(), owner->get_id(), tractored->ship, true, true, REP_HOSTILE_MAXIMUM);
		}
		break;
	}

	case CONTROLLER_MSG_LOOT_CREATED:
	{
		// The target's dropped cargo became loot: collect it - or shoot it
		// once the hold is full.
		const LootCreatedMessage* created = static_cast<const LootCreatedMessage*>(data);
		if ((state == 11 || state == 12) && created->owner == target && created->good == good)
		{
			loot.insert(created->id);
			if (state == 11)
			{
				float occupied = static_cast<float>(owner->get_cargo_occupied());
				if (occupied / owner->get_cargo_hold_size() > SCAN_CARGO_FULL)
				{
					state = 12;
					if (timer < 0.0f)
					{
						timer = SCAN_LOOT_DELAY;
					}
				}
				else if (loot.size() == 1 && timer < 0.0f)
				{
					timer = SCAN_LOOT_DELAY;
				}
			}
		}
		break;
	}
	}

	return get_status();
}

// Hands out the directives the scan made.
int ScanTask::update(DirectiveList& directives)
{
	directives = this->directives;
	this->directives.release_all();
	return get_status();
}
