#include "ContentInternal.h"
#include "PlayerClasses.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * EncounterDesc.cpp
 *
 * The descriptions of the encounters: the mission texts' parameters, the
 * battle's spawners with their groups of ships and solars, and the comm
 * conditions the spawners start for the encounter's events (their lines'
 * speakers and audiences are found by the spawner's test of the line's
 * rule).
 */

// ---- Descriptions -----------------------------------------------------------

EncounterDesc::EncounterDesc(int kind)
	: mission(nullptr), kind(kind), system(nullptr), mc_costume(0), voice(0), offer_base(0),
	offer_group(static_cast<unsigned int>(-1)), enemy_group(static_cast<unsigned int>(-1)), level(0.0f), reward(0),
	rep_hit(0.0f), rep_reward(0.0f), mission_type(0)
{
}

EncounterDesc::~EncounterDesc()
{
}

// The parameters of the mission texts the description knows.
bool EncounterDesc::append_param(int param, FmtStr* text)
{
	switch (param)
	{
	case 1:
		text->append_rep_group(offer_group);
		return true;
	case 2:
		text->append_rep_group(enemy_group);
		return true;
	case 7:
		text->append_int(reward);
		return true;
	case 8:
		text->append_int(static_cast<int>(rep_reward * 100.0f));
		return true;
	case 9:
		text->append_int(static_cast<int>(rep_hit * 100.0f));
		return true;
	case 11:
		text->append_int(static_cast<int>(level));
		return true;
	case 12:
		text->append_base(offer_base);
		return true;
	case 14:
	{
		unsigned int name;
		pub::System::GetName(system->get_id(), name);
		text->append_string(name);
		return true;
	}
	}
	return false;
}

BattleEncounterDesc* EncounterDescRef::operator->() const
{
	return static_cast<BattleEncounterDesc*>(desc);
}

BattleEncounterDesc::BattleEncounterDesc(int kind) : EncounterDesc(kind)
{
}

BattleEncounterDesc::~BattleEncounterDesc()
{
	release_names();
}

void BattleEncounterDesc::release_names()
{
	if (npc.name.strid == 0 && npc.call_sign.strid == 0)
	{
		return;
	}

	// The ship that has the names keeps them while its group is in space.
	bool found = false;
	bool keep = false;
	for (BattleShipSpawner* spawner : { static_cast<BattleShipSpawner*>(&pre_battle), &main_battle })
	{
		for (EncounterShipGroups::iterator group = spawner->groups.begin(); !found && group != spawner->groups.end();
			++group)
		{
			for (const EncounterShipSpawn& ship : group->ships)
			{
				if (ship.name != nullptr)
				{
					found = true;
					keep = group->spawned;
					break;
				}
			}
		}
	}
	if (found && keep)
	{
		return;
	}

	FactionNames* names = FindFactionNames(npc.affiliation);

	int letter = 0;
	int number = 0;
	GetCallSign(npc.name, npc.call_sign, letter, number);
	if (letter != 0 && number != 0)
	{
		names->release_name(letter, number, true);
	}
	else
	{
		int ship_name = 0;
		GetLargeShipName(npc.name, npc.call_sign, ship_name);
		if (ship_name != 0)
		{
			names->release_large_ship_name(ship_name, true);
		}
	}

	int first = 0;
	GetFirstName(npc.name, npc.call_sign, first);
	int last = -1;
	GetLastName(npc.name, npc.call_sign, last);
	names->release_formation(first, last, true);
}

void BattleEncounterDesc::count_loot(EncounterShipGroups& groups, const VignetteCriticalLoot*& loot, int& count)
{
	for (EncounterShipGroup& group : groups)
	{
		for (EncounterShipSpawn& ship : group.ships)
		{
			for (EncounterObjectPart& part : ship.parts)
			{
				if (part.kind == PART_CRITICAL_LOOT)
				{
					loot = part.critical_loot;
					count += part.loot.count;
					if (count > 1)
					{
						break;
					}
				}
			}
		}
	}
}

// The parameters of a battle's texts: 3 / 4 the solars, 5 the critical
// loot, 6 the target's name, 13 the battle's zone.
bool BattleEncounterDesc::append_param(int param, FmtStr* text)
{
	if (EncounterDesc::append_param(param, text))
	{
		return true;
	}

	switch (param)
	{
	case 3:
		for (const EncounterSolarGroup& group : main_solars.groups)
		{
			if (group.kind == 0)
			{
				text->append_installation(group.solar->string_id);
				return true;
			}
		}
		break;

	case 4:
	{
		// The name of the defensive solars; the next string id is its plural.
		int count = 0;
		const KillableSolar* solar = nullptr;
		for (const EncounterSolarGroup& group : main_solars.groups)
		{
			if (group.kind == 1 || group.kind == 2)
			{
				solar = group.solar;
				if (++count > 1)
				{
					text->append_installation(solar->string_id + 1);
					return true;
				}
			}
		}
		if (count != 0)
		{
			text->append_installation(solar->string_id);
			return true;
		}
		break;
	}

	case 5:
	{
		const VignetteCriticalLoot* loot = nullptr;
		int count = 0;
		count_loot(pre_battle.groups, loot, count);
		if (count <= 1)
		{
			count_loot(main_battle.groups, loot, count);
			if (count <= 1)
			{
				for (EncounterSolarGroup& group : main_solars.groups)
				{
					for (EncounterObjectPart& part : group.parts)
					{
						if (part.kind == PART_CRITICAL_LOOT)
						{
							loot = part.critical_loot;
							count += part.loot.count;
							if (count > 1)
							{
								break;
							}
						}
					}
				}
			}
		}
		if (count == 0)
		{
			return false;
		}
		text->append_loot(loot->name);
		return true;
	}

	case 6:
	{
		int letter = 0;
		int number = 0;
		GetCallSign(npc.name, npc.call_sign, letter, number);
		if (letter != 0 && number != 0)
		{
			text->append_string(letter);
			text->append_string(number);
			return true;
		}

		int ship_name = 0;
		GetLargeShipName(npc.name, npc.call_sign, ship_name);
		if (ship_name == 0)
		{
			break;
		}
		text->append_string(FindFactionNames(npc.affiliation)->get_large_ship_desig());
		text->append_string(ship_name);
		return true;
	}

	case 13:
	{
		const Vector& position = pre_battle.active ? pre_battle.position
			: main_battle.active ? main_battle.position : main_solars.position;
		text->append_zone_id(GetVignetteZone(system, position));
		return true;
	}
	}

	return false;
}

bool CreateEncounter(EncounterDesc* desc, EncounterGroup*& group)
{
	EncounterGroup* encounter = nullptr;
	if (desc->kind > 0 && desc->kind <= 3)
	{
		encounter = new BattleEncounter(desc);
	}
	group = encounter;
	return encounter != nullptr;
}

EncounterShipGroup::EncounterShipGroup()
	: required(true), spawned(false), ends_ship_objectives(false), spawn_kind(SPAWN_WITH_PREVIOUS), spawn_value(-1),
	system(nullptr), attitude(ENCOUNTER_NO_ATTITUDE), queue(0), dock_index(-1), formation("transport_liberty")
{
	static int last_id = 0;
	id = ++last_id;
}

// ---- Comm conditions --------------------------------------------------------

EncounterCommLine::EncounterCommLine() : GcsPlayerLine(nullptr), speaker(0), audience(0), ready(false)
{
}

GcsCopyableLine* EncounterCommLine::clone()
{
	return new EncounterCommLine(*this);
}

bool EncounterCommLine::can_send()
{
	return GcsPlayerLine::can_send() && ready;
}

void GcsCopyableSequence::clone_lines()
{
	std::vector<GcsLine*> copies;
	for (GcsLine* line : lines)
	{
		copies.push_back(static_cast<GcsCopyableLine*>(line)->clone());
	}
	lines = copies;
}

bool EncounterCondition::is_valid()
{
	if (!started)
	{
		return false;
	}
	for (GcsLine* line : lines)
	{
		if (!line->can_send())
		{
			return false;
		}
	}
	return true;
}

GcsCopyableSequence* EncounterCondition::clone() const
{
	EncounterCondition* copy = new EncounterCondition(*this);
	copy->clone_lines();
	return copy;
}

// ---- Spawners ---------------------------------------------------------------

EncounterSpawner::EncounterSpawner() : MessageHandler(g_message_router), active(false)
{
}

void EncounterSpawner::start_conditions(int event, EncounterGroup* group, MPlayer* player)
{
	for (EncounterCondition& condition : conditions)
	{
		if (condition.event == event)
		{
			prepare(&condition, group, player);

			EncounterRuleMessage message(MSG_ENCOUNTER_RULE, &condition);
			send_delayed_message(&message, condition.delay, group->get_id());
		}
	}
}

void EncounterSpawner::prepare(EncounterCondition* condition, EncounterGroup* group, MPlayer* player)
{
	condition->started = true;

	for (GcsLine* it : condition->lines)
	{
		EncounterCommLine* line = static_cast<EncounterCommLine*>(it);
		line->lines.clear();
		line->clients.clear();
		test_rule(true, line, group, player);
		test_rule(false, line, group, player);

		const TString<64> variant = GetLineVariant(line->line, "-", line->get_voice());
		line->lines.push_back(pub::GetNicknameId(variant));
		line->text = 19001;
		line->ready = true;
	}
}

bool EncounterSpawner::test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player)
{
	return group->test_rule(done, rule, player);
}

bool BattleShipSpawner::test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player)
{
	if (done)
	{
		return EncounterSpawner::test_rule(true, rule, group, player);
	}
	if (rule->audience != COMM_PLAYERS_IN_RANGE && rule->audience != COMM_PLAYERS_OUT_OF_RANGE)
	{
		return EncounterSpawner::test_rule(false, rule, group, player);
	}
	if (player == nullptr)
	{
		// As shipped: without a player the speaker's test answers.
		return EncounterSpawner::test_rule(true, rule, group, nullptr);
	}

	const bool in_range = rule->audience == COMM_PLAYERS_IN_RANGE;
	std::vector<MPlayer*>& players = group->mission->get_players();
	rule->clients.reserve(players.size());

	const Vector position = player->get_ship()->get_position();
	for (MPlayer* other : players)
	{
		if (other->get_ship() == nullptr)
		{
			continue;
		}
		const float distance = (other->get_ship()->get_position() - position).magnitude_squared();
		if (in_range ? distance < BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
		{
			rule->clients.push_back(other->get_client());
		}
	}
	return true;
}

bool MainBattleSolarSpawner::test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player)
{
	if (done)
	{
		return EncounterSpawner::test_rule(true, rule, group, player);
	}
	if (rule->audience != COMM_PLAYERS_IN_RANGE && rule->audience != COMM_PLAYERS_OUT_OF_RANGE)
	{
		return EncounterSpawner::test_rule(false, rule, group, player);
	}
	if (player == nullptr)
	{
		// The encounter's test: the range from the battle.
		return EncounterSpawner::test_rule(false, rule, group, nullptr);
	}

	const bool in_range = rule->audience == COMM_PLAYERS_IN_RANGE;
	std::vector<MPlayer*>& players = group->mission->get_players();
	rule->clients.reserve(players.size());

	const Vector position = player->get_ship()->get_position();
	for (MPlayer* other : players)
	{
		if (other->get_ship() == nullptr)
		{
			continue;
		}
		const float distance = (other->get_ship()->get_position() - position).magnitude_squared();
		if (in_range ? distance <= BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
		{
			rule->clients.push_back(other->get_client());
		}
	}
	return true;
}
