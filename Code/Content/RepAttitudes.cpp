#include <math.h>
#include <string.h>

#include <Common/CEquip.h>
#include <Common/DamageList.h>
#include <Common/ObjectType.h>
#include <Server/Space/SpaceMessages.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"

/*
 * RepAttitudes.cpp
 *
 * The attitudes of the objects around the players: an object a player keeps
 * hitting gets angry, warns him and finally turns hostile to him (SpaceSupport's
 * CONTROLLER_MSG_DAMAGE), a player's kill changes his reputation, and every
 * update the friends of an object turn against whatever is hostile to it.
 */

namespace
{
	// The anger of an object hit by a player: per second of hits, per unit of
	// damage, when it warns him and when it turns hostile.
	const float ANGER_PER_SECOND = 10.0f;
	const float ANGER_PER_DAMAGE = 50.0f;
	const float ANGER_WARN = 25.0f;
	const float ANGER_HOSTILE = 50.0f;

	// Two attitudes this close are the same.
	const double ATTITUDE_EPSILON = 0.01;

	// The objects that can take offence at a hit: the ships, the stations,
	// satellites, weapons platforms and depots.
	const unsigned int ANGRY_TYPES = OBJ_SHIPS | OBJ_MISSION_SATELLITE | OBJ_DESTROYABLE_DEPOT | OBJ_WEAPONS_PLATFORM |
		OBJ_STATION | OBJ_SATELLITE;

	// The objects whose attitudes an update works on, and how near they have
	// to be to each other and to the player's ship.
	const unsigned int ATTITUDE_TYPES = OBJ_SHIPS | OBJ_DESTROYABLE_DEPOT | OBJ_WEAPONS_PLATFORM | OBJ_STATION |
		OBJ_TRADELANE_RING | OBJ_JUMP_GATE | OBJ_DOCKING_RING;
	const float ATTITUDE_RANGE = 5000.0f;

	// The most objects of an update.
	const unsigned int MAX_OBJECTS = 32;

	// The attitude an object turns to.
	const float HOSTILE_ATTITUDE = REP_HOSTILE;

	// A player's ship hit an object (a solar's part: its parent). The object
	// gets angry; it warns the player once, then turns hostile to him with
	// the ships of its formation. A missile or a cruise disruptor makes it
	// hostile at once.
	void ReactToDamage(const DamageMessage* info)
	{
		DamageMessage hit = *info;
		if (static_cast<int>(hit.cause) < DC_GUN || static_cast<int>(hit.cause) > DC_MINE)
		{
			return;
		}
		if (FindPlayerByShip(hit.inflictor) == nullptr || hit.inflictor == hit.object)
		{
			return;
		}

		unsigned int parent = 0;
		if (pub::SpaceObj::GetSolarParent(hit.object, parent) == 0)
		{
			hit.object = parent;
		}

		unsigned int type = 0;
		if (hit.object != 0)
		{
			pub::SpaceObj::GetType(hit.object, type);
			if ((type & ANGRY_TYPES) == 0)
			{
				return;
			}
		}

		int inflictor_rep = -1;
		pub::SpaceObj::GetRep(hit.inflictor, inflictor_rep);
		unsigned int inflictor_faction = static_cast<unsigned int>(-1);
		pub::Reputation::GetAffiliation(inflictor_rep, inflictor_faction);
		int victim_rep = -1;
		pub::SpaceObj::GetRep(hit.object, victim_rep);
		unsigned int victim_faction = static_cast<unsigned int>(-1);
		pub::Reputation::GetAffiliation(victim_rep, victim_faction);

		// A depot's cargo pod destroyed costs reputation with its faction.
		if (type == OBJ_DESTROYABLE_DEPOT && hit.relativeHealth <= 0.0f && hit.equipType == CEquip::CARGO_POD_TYPE)
		{
			ApplyBribe(inflictor_rep, -0.1f, victim_faction, true);
		}

		if (inflictor_rep == -1 || victim_rep == -1 ||
			(inflictor_faction == static_cast<unsigned int>(-1) && victim_faction == static_cast<unsigned int>(-1)))
		{
			return;
		}

		float player_attitude = 0.0f;
		pub::Reputation::GetAttitude(inflictor_rep, victim_rep, player_attitude);
		float attitude = 0.0f;
		pub::Reputation::GetAttitude(victim_rep, inflictor_rep, attitude);
		if (player_attitude <= REP_HOSTILE || attitude <= REP_HOSTILE || attitude >= REP_FRIEND_MAXIMUM)
		{
			return;
		}

		double now = 0.0;
		pub::GetRwTime(now);

		SystemInfo* system = GetSystemInfo(hit.system);
		ObjDistance* npc = system->find_object(hit.inflictor);
		if (npc == nullptr)
		{
			return;
		}

		// No anger while the single player's mission holds his ship.
		if (pub::SinglePlayer())
		{
			MPlayer* player = GetFirstPlayer();
			if (player != nullptr && player->get_mission() != 0 && player->ship != nullptr && player->ship->is_in_combat())
			{
				return;
			}
		}

		ObjDistance::Attacker* attacker = nullptr;
		if (!npc->get_attacker(hit.object, attacker))
		{
			return;
		}

		AngerMessage message;
		message.playerShip = hit.inflictor;
		message.object = hit.object;
		message.system = system->get_id();

		if (static_cast<int>(hit.cause) == DC_MISSILE || static_cast<int>(hit.cause) == DC_CRUISE_DISRUPTOR)
		{
			message.hostile = 1;
			SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, &message);
			pub::Reputation::SetAttitude(victim_rep, inflictor_rep, REP_HOSTILE_MAXIMUM);
			return;
		}

		float elapsed = static_cast<float>(now - attacker->last_time);
		attacker->last_time = static_cast<float>(now);
		if (attacker->ship != hit.object)
		{
			attacker->ship = hit.object;
			attacker->first_time = static_cast<float>(now);
			attacker->anger_time = static_cast<float>(now);
			elapsed = 0.0f;
		}

		// Hits a second or more apart start the time anew; a second of hits
		// adds to the anger.
		if (elapsed > 1.0)
		{
			attacker->anger_time = static_cast<float>(now);
		}
		if (static_cast<float>(now - attacker->anger_time) > 1.0f)
		{
			attacker->anger_time = static_cast<float>(now);
			attacker->anger += ANGER_PER_SECOND;
		}
		attacker->anger += hit.relativeDamage * ANGER_PER_DAMAGE;

		if (attacker->anger >= ANGER_HOSTILE && !attacker->hostile)
		{
			attacker->hostile = true;
			message.hostile = 1;
			SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, &message);
			pub::Reputation::SetAttitude(victim_rep, inflictor_rep, REP_HOSTILE_MAXIMUM);

			NpcShip* ship = system->find_npc_ship(hit.object);
			if (ship != nullptr && ship->leader != -1)
			{
				for (NpcShip* member : system->ships)
				{
					if (member->leader == ship->leader)
					{
						int rep = -1;
						pub::SpaceObj::GetRep(member->get_id(), rep);
						pub::Reputation::SetAttitude(rep, inflictor_rep, REP_HOSTILE_MAXIMUM);
					}
				}
			}
		}
		else if (attacker->anger > ANGER_WARN && !attacker->warned)
		{
			attacker->warned = true;
			message.hostile = 0;
			SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, &message);
		}
	}

	// An object near a player in an update and its attitudes towards the
	// others.
	struct RepObject
	{
		void clear()
		{
			valid = true;
			object = 0;
			type = 0;
			affiliation = static_cast<unsigned int>(-1);
			rep = -1;
			is_player = false;
			memset(attitudes, 0, sizeof(attitudes));
		}

		bool valid;
		unsigned int object;				// 0: none
		Vector position;
		unsigned int type;
		unsigned int affiliation;
		int rep;
		bool is_player;
		float attitudes[MAX_OBJECTS];		// towards the other objects, by index
	};

	// The objects of an update.
	RepObject s_objects[MAX_OBJECTS];

	// One object found near a player's ship: invalid if the content leaves it
	// alone (in single player the system's own ids, a story ship, a ship in
	// a trade lane) or its place or reputation is not known.
	void ReadRepObject(SystemInfo& system, const std::vector<MPlayer*>& players, bool multiplayer, unsigned int id,
		RepObject& object)
	{
		object.clear();
		object.object = id;
		for (MPlayer* player : players)
		{
			if (player->ship != nullptr && player->ship->get_id() == id)
			{
				object.is_player = true;
			}
		}
		if (object.object == 0)
		{
			return;
		}

		bool skip = false;
		NpcShip* npc = system.find_npc_ship(id);
		if (npc != nullptr)
		{
			if (!multiplayer && (npc->creation_type == 0 || npc->creation_type == 1))
			{
				skip = true;
			}
			if (npc->in_trade_lane())
			{
				skip = true;
			}
		}

		const std::vector<unsigned int>& left_alone = system.get_solars();
		if ((!multiplayer && std::find(left_alone.begin(), left_alone.end(), id) != left_alone.end()) || skip)
		{
			object.valid = false;
			return;
		}

		Matrix orientation;
		const int located = pub::SpaceObj::GetLocation(object.object, object.position, orientation);
		object.type = 0;
		pub::SpaceObj::GetType(object.object, object.type);
		int has_rep = 0;
		if ((object.type & OBJ_SOLARS) == 0 || (has_rep = pub::SpaceObj::GetSolarRep(object.object, object.rep)) != 0)
		{
			has_rep = pub::SpaceObj::GetRep(object.object, object.rep);
		}
		const int affiliated = pub::Reputation::GetAffiliation(object.rep, object.affiliation);
		if (located != 0 || has_rep != 0 || affiliated != 0)
		{
			object.object = 0;
			object.valid = false;
		}
	}

	bool IsUsable(const RepObject& object)
	{
		return object.valid && object.object != 0;
	}

	bool IsNear(const RepObject& a, const RepObject& b)
	{
		return sqrtf((a.position - b.position).magnitude_squared()) <= ATTITUDE_RANGE;
	}

	// Object 'a' turns hostile to 'enemy' and tells SpaceSupport that it helps
	// 'friend_object'.
	void TakeSides(const RepObject& a, const RepObject& enemy, const RepObject& friend_object, unsigned int system)
	{
		pub::Reputation::SetAttitude(a.rep, enemy.rep, HOSTILE_ATTITUDE);

		ShipObjectMessage message;
		message.system = system;
		message.ship = a.object;
		message.object = friend_object.object;
		SendContentMessage(g_space_support_id, CONTENT_MSG_HELP, &message);
	}

	// The objects near one player's ship: an affiliated object turns hostile
	// to whatever is hostile to the objects it likes near it.
	void UpdatePlayerAttitudes(SystemInfo& system, MPlayer* player, bool multiplayer)
	{
		const std::vector<MPlayer*>& players = system.get_players();
		const Vector position = player->ship->get_position();
		unsigned int ids[MAX_OBJECTS];
		unsigned int count = 0;
		pub::System::ScanObjects(system.get_id(), ids, MAX_OBJECTS, position, ATTITUDE_RANGE, ATTITUDE_TYPES, count);

		for (unsigned int i = 0; i < count; i++)
		{
			ReadRepObject(system, players, multiplayer, ids[i], s_objects[i]);
		}

		for (unsigned int m = 0; m < count; m++)
		{
			if (!IsUsable(s_objects[m]))
			{
				continue;
			}
			for (unsigned int j = 0; j < count; j++)
			{
				if (!IsUsable(s_objects[j]))
				{
					continue;
				}
				if (m == j)
				{
					s_objects[m].attitudes[j] = 0.0f;
				}
				else
				{
					pub::Reputation::GetAttitude(s_objects[m].rep, s_objects[j].rep, s_objects[m].attitudes[j]);
				}
			}
		}

		for (unsigned int n = 0; n < count; n++)
		{
			const RepObject& a = s_objects[n];
			if (!IsUsable(a) || a.affiliation == static_cast<unsigned int>(-1))
			{
				continue;
			}

			for (unsigned int j = 0; j < count; j++)
			{
				const RepObject& b = s_objects[j];
				if (n == j || !IsUsable(b) || !IsNear(a, b))
				{
					continue;
				}

				const float a_to_b = a.attitudes[j];
				if (a_to_b < REP_FRIENDLY)
				{
					continue;
				}

				for (unsigned int k = 0; k < count; k++)
				{
					const RepObject& c = s_objects[k];
					if (j == k || !IsUsable(c))
					{
						continue;
					}
					if ((b.is_player && c.is_player) ||
						(b.affiliation == static_cast<unsigned int>(-1) && c.affiliation == static_cast<unsigned int>(-1)))
					{
						continue;
					}
					// A trade lane ring does not take sides between rings.
					if ((a.type & OBJ_TRADELANE_RING) != 0 &&
						((b.type & OBJ_TRADELANE_RING) != 0 || (c.type & OBJ_TRADELANE_RING) != 0))
					{
						continue;
					}
					if (!IsNear(b, c))
					{
						continue;
					}

					const float a_to_c = a.attitudes[k];
					if (a_to_c < REP_HOSTILE)
					{
						continue;
					}

					// Whether c is hostile to b (for an unaffiliated c: b to c).
					const bool hostile = c.affiliation == static_cast<unsigned int>(-1) ? b.attitudes[k] <= REP_HOSTILE :
						c.attitudes[j] <= REP_HOSTILE;
					if (!hostile)
					{
						continue;
					}

					const bool a_likes_c = a_to_c >= REP_FRIENDLY;
					if (b.affiliation == static_cast<unsigned int>(-1))
					{
						if (!a_likes_c)
						{
							continue;
						}

						// b (unaffiliated: a player) and c, both liked by a.
						// If c's attitude towards b is not b's reputation
						// with c's faction (c has a grudge of its own), a
						// takes c's side against b; else b's against c.
						float reputation = 0.0f;
						pub::Reputation::GetReputation(b.rep, c.affiliation, reputation);
						const bool unchanged = fabs(reputation - c.attitudes[j]) < ATTITUDE_EPSILON + ATTITUDE_EPSILON;
						if (!unchanged)
						{
							if (a_to_b < REP_FRIEND_MAXIMUM)
							{
								TakeSides(a, b, c, system.get_id());
							}
						}
						else if (a_to_c < REP_FRIEND_MAXIMUM)
						{
							TakeSides(a, c, b, system.get_id());
						}
					}
					else if (!a_likes_c && a_to_c < REP_FRIEND_MAXIMUM && a_to_c > REP_HOSTILE)
					{
						// a takes b's side against c unless it likes c as
						// well.
						TakeSides(a, c, b, system.get_id());
					}
				}
			}
		}
	}
}

// Every update: in every system with players, the objects near each
// player's ship (the interval is not used).
void UpdateRepAttitudes(float interval)
{
	const bool multiplayer = !pub::SinglePlayer();
	for (std::pair<const unsigned int, SystemInfo>& entry : GetSystemInfos())
	{
		SystemInfo& system = entry.second;
		for (MPlayer* player : system.get_players())
		{
			if (player->ship != nullptr)
			{
				UpdatePlayerAttitudes(system, player, multiplayer);
			}
		}
	}
}

void SpaceSupport::on_damage(const DamageMessage* info)
{
	ReactToDamage(info);
}

// The reputation change of a player's kill of an NPC object.
void SpaceSupport::on_kill(const ObjDistance* npc, const unsigned int& killer)
{
	if (g_att_clamp)
	{
		return;
	}

	MPlayer* player = FindPlayerByShip(killer);
	if (player == nullptr)
	{
		return;
	}

	int rep;
	pub::SpaceObj::GetRep(npc->id, rep);
	unsigned int faction;
	pub::Reputation::GetAffiliation(rep, faction);

	const float change = GetEmpathyEvent(faction, EMPATHY_OBJECT_DESTRUCTION);
	if (change != REP_NEUTRAL)
	{
		ApplyBribe(player->get_rep(), change, faction, true);
	}
}
