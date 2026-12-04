#include <Common/AIOps.h>

#include "ContentInternal.h"

/*
 * NpcDirectives.cpp
 *
 * NpcDirectives: an NPC object (an NPC ship or a player's ship) that works
 * through a list of directives one at a time. A directive whose execute
 * returns false is done at once; the others end with the AI's directive
 * event, which moves on to the next one. The object also keeps the ships
 * that threatened it, its group and position in a formation, and its ship
 * classes.
 */

NpcDirectives::NpcDirectives(const NpcDirectivesInfo* info) : ObjDistance(info), in_combat(false), being_scanned(false),
	lane_entry_ring(0), lane_end_ring(0), members(info->get_members()), ship_arch(info->get_ship_arch()),
	formation_position(info->get_formation_position()), formation(info->get_formation()), leader(info->get_leader_id()),
	priority(info->get_priority()), controller(info->get_controller())
{
}

unsigned int NpcDirectives::get_cargo_hold_size() const
{
	unsigned int size;
	pub::GetCargoHoldSize(ship_arch, size);
	return size;
}

unsigned int NpcDirectives::get_cargo_occupied() const
{
	unsigned int occupied = 0;
	pub::SpaceObj::GetCargoSpaceOccupied(id, occupied);
	return occupied;
}

void NpcDirectives::add_threat(const unsigned int& ship, float value)
{
	if (IsNullID(ship))
	{
		return;
	}

	for (std::vector<Threat>::iterator it = threats.begin(); it != threats.end(); ++it)
	{
		if (it->first == ship)
		{
			it->second += value;
			return;
		}
	}
	threats.push_back(Threat(ship, value));
}

// The player's ship with the highest threat, and the ship of any kind with
// the highest threat (0 if none; on a tie the later one wins).
void NpcDirectives::get_top_threats(unsigned int& player, unsigned int& any) const
{
	Threat best_any(0, 0.0f);
	Threat best_player(0, 0.0f);

	for (std::vector<Threat>::const_iterator it = threats.begin(); it != threats.end(); ++it)
	{
		if (FindPlayerByShip(it->first) != nullptr && it->second >= best_player.second)
		{
			best_player = *it;
		}
		if (it->second >= best_any.second)
		{
			best_any = *it;
		}
	}

	player = best_player.first;
	any = best_any.first;
}

bool NpcDirectives::is_member(const unsigned int& id) const
{
	return find_member(id) != members.end();
}

// Whether one of the ship class's archetypes is a member.
bool NpcDirectives::is_class_member(const unsigned int& arch) const
{
	const VectorSet<unsigned int>* ship_class = FindShipClass(arch);
	if (ship_class == nullptr)
	{
		return false;
	}

	for (std::vector<unsigned int>::const_iterator it = ship_class->begin(); it != ship_class->end(); ++it)
	{
		if (is_member(*it))
		{
			return true;
		}
	}
	return false;
}

// The leader of the NPC's formation (the NPC itself if it leads or flies
// alone).
NpcDirectives* NpcDirectives::get_leader()
{
	if (formation_position != 0 && leader != -1)
	{
		std::vector<NpcDirectives*> group;
		CollectFollowers(group, leader);
		return group.front();
	}
	return this;
}

void NpcDirectives::set_leader(int leader, unsigned int a, uintptr_t b)
{
	this->leader = leader;
	formation_position = a;
	formation = b;
}

void NpcDirectives::set_lane_rings(const unsigned int& a, const unsigned int& b)
{
	lane_entry_ring = a;
	lane_end_ring = b;
}

bool NpcDirectives::in_trade_lane() const
{
	return lane_entry_ring != 0;
}

void NpcDirectives::get_lane_rings(unsigned int& a, unsigned int& b) const
{
	a = lane_entry_ring;
	b = lane_end_ring;
}

void NpcDirectives::cancel_directives()
{
	pub::AI::DirectiveCancelOp op;
	pub::AI::SubmitDirective(id, &op);
	reset_directives();
}

void NpcDirectives::add_directive(NpcDirective* directive)
{
	directives.add(directive);
}

void NpcDirectives::directive_event(unsigned int, unsigned int)
{
	if (!directives.empty())
	{
		next_directive();
	}
}

void NpcDirectives::set_directives(const DirectiveList& list, pub::AI::DirectivePriority priority)
{
	this->priority = priority;
	cancel_directives();
	directives = list;
	current_it = directives.end();
	next_directive();
}

// Takes the directives of another NPC (a wing member those of its leader); a
// dock directive first in the list docks at the docking point reserved for
// this ship, if there is one.
void NpcDirectives::copy_directives(const NpcDirectives& other)
{
	cancel_directives();
	directives = other.directives;

	if (!directives.empty() && directives.front()->get_type() == NPC_DIRECTIVE_DOCK)
	{
		NpcDockDirective* dock = static_cast<NpcDockDirective*>(directives.front());
		unsigned int index;
		if (FindDockReservation(id, dock->op.target, index, nullptr))
		{
			dock->op.useIndex = true;
			dock->op.index = index;
		}
	}

	current_it = directives.end();
	next_directive();
}

// The current directive is done: it is dropped and the next one executed
// (with none running, the first one).
void NpcDirectives::next_directive()
{
	COMPTR<NpcDirective> directive;

	if (current_it != directives.end())
	{
		current_it = directives.release(current_it);
		if (current_it != directives.end())
		{
			directive = *current_it;
		}
	}
	else if (!directives.empty())
	{
		current_it = directives.begin();
		directive = *current_it;
	}

	if (directive != nullptr)
	{
		current = directive;
		if (!directive->execute(this))
		{
			next_directive();
		}
	}
}

void NpcDirectives::restart_directives()
{
	current_it = directives.end();
	next_directive();
}

bool NpcDirectives::directives_done() const
{
	return directives.empty();
}

COMPTR<NpcDirective>* NpcDirectives::get_current()
{
	return &current;
}

void NpcDirectives::release_current()
{
	current.free();
}

bool NpcDirectives::submit_directive(pub::AI::BaseOp* op)
{
	return pub::AI::SubmitDirective(id, op) == 1;
}

pub::AI::DirectivePriority NpcDirectives::get_priority() const
{
	return priority;
}

void NpcDirectives::set_priority(const pub::AI::DirectivePriority& priority)
{
	this->priority = priority;
	pub::AI::set_directive_priority(id, priority);
}
