#include <math.h>

#include <Common/ObjectType.h>

#include "MissionBases.h"
#include "GCS/GcsInternal.h"

/*
 * LineParts.cpp
 *
 * The comm line itself (GcsLine: sent with pub::SpaceObj::SendComm, recorded
 * by the manager in multiplayer, where the client reports no end of a comm),
 * the line to players, and the pieces every line is built from: the random
 * variant of a voice line, the message id prefixes of bases, factions,
 * systems, ships and goods, the call signs and numbers.
 */

namespace
{
	// How long the manager waits after the end of a line in multiplayer.
	const float RECORD_EXTRA_TIME = 1.25f;

	// The length a line counts with when a voice line's length is not known.
	const float UNKNOWN_LINE_LENGTH = 5.0f;

	// The formation designations' string ids start after this one.
	const int FORMATION_DESIGNATION_BASE = 197807;

	// The variant of a line with 'count' variants: low numbers are more
	// likely than high ones.
	int PickVariant(int count)
	{
		const float max = static_cast<float>(count);
		return static_cast<int>(floor(max - cos(rand() / 32768.0f * (PI / 2.0)) * (max - 1.0f) + 0.5));
	}

	// The legality suffix of the faction of an NPC; no kind (an empty line)
	// if the faction has no [FactionProps].
	void AddLegality(TString<64>& line, NpcShip* npc)
	{
		const FactionProps* props = FindFactionProps(npc->rep->get_affiliation());
		if (props == nullptr)
		{
			line = nullptr;
		}
		else if (props->legality == 1)
		{
			line += "_leg";
		}
		else
		{
			line += "_ill";
		}
	}
}

// ---- GcsLine ------------------------------------------------------------

bool GcsLine::can_send()
{
	return text != 0 && system != nullptr && system->find_object(sender) != nullptr && !lines.empty();
}

void GcsLine::send()
{
	const int count = static_cast<int>(lines.size());
	unsigned int ids[16];
	for (int i = 0; i < count; i++)
	{
		ids[i] = lines[i];
	}

	if (costume != 0)
	{
		Costume appearance;
		pub::GF::GetCostumeByID(costume, appearance);
		SendNpcComm(system, sender, receiver, ids, count, voice, sender_name, &appearance, text, 0.5f, true);
	}
	else
	{
		SendNpcComm(system, sender, receiver, ids, count, voice, sender_name, nullptr, text, 0.5f, true);
	}

	if (!pub::SinglePlayer())
	{
		GcsManager::instance.add_record(system->get_id(), sender, receiver, lines.back(), get_length() + RECORD_EXTRA_TIME);
	}
}

bool GcsLine::is_done(const CommCompleteMessage& done)
{
	return system->get_id() == done.system && receiver == done.arg2 && sender == done.arg1 &&
		lines.back() == done.arg3;
}

float GcsLine::get_length()
{
	unsigned int id = voice;
	if (id == 0)
	{
		pub::SpaceObj::GetVoiceID(sender, id);
	}

	float length = 0.0f;
	for (unsigned int line : lines)
	{
		const float part = GetVoiceLineLength(id, line);
		if (part == -1.0f)
		{
			return UNKNOWN_LINE_LENGTH;
		}
		length += part;
	}
	return length;
}

void GcsLine::add_line(TString<64> name)
{
	lines.push_back(pub::GetNicknameId(name));
}

// ---- GcsPlayerLine ------------------------------------------------------

GcsPlayerLine::GcsPlayerLine(SystemInfo* sys) : GcsCopyableLine(sys, 0, 0)
{
}

bool GcsPlayerLine::can_send()
{
	for (unsigned int client : clients)
	{
		MPlayer* player = FindPlayer(client);
		if (player != nullptr && player->has_ship())
		{
			// As shipped: a sender that is still alive keeps the line from
			// being sent.
			if (sender != 0 && pub::SpaceObj::ExistsAndAlive(sender))
			{
				return false;
			}
			return !lines.empty();
		}
	}
	return false;
}

// Sends the line to the ship of each player of the list; in multiplayer the
// last one is recorded.
void GcsPlayerLine::send()
{
	const int count = static_cast<int>(lines.size());
	unsigned int ids[16];
	for (int i = 0; i < count; i++)
	{
		ids[i] = lines[i];
	}

	// (The shipped code built the costume in a block and used its address
	// after the block.)
	Costume buffer;
	const Costume* appearance = nullptr;
	if (costume != 0)
	{
		pub::GF::GetCostumeByID(costume, buffer);
		appearance = &buffer;
	}

	MPlayer* player = nullptr;
	for (unsigned int client : clients)
	{
		player = FindPlayer(client);
		if (player == nullptr)
		{
			continue;
		}

		if (player->has_ship())
		{
			system = player->get_system();
			SendNpcComm(system, sender, player->get_ship_id(), ids, count, voice, sender_name, appearance, text, 0.0f, false);
		}
		else
		{
			player = nullptr;
		}
	}

	if (!pub::SinglePlayer() && player != nullptr)
	{
		GcsManager::instance.add_record(system->get_id(), sender, player->get_ship_id(), lines.back(),
			get_length() + RECORD_EXTRA_TIME);
	}
}

bool GcsPlayerLine::is_done(const CommCompleteMessage& done)
{
	for (unsigned int client : clients)
	{
		MPlayer* player = FindPlayerByShip(done.arg2);
		if (player != nullptr && player->client == client && sender == done.arg1 && lines.back() == done.arg3)
		{
			return true;
		}
	}
	return false;
}

GcsCopyableLine* GcsPlayerLine::clone()
{
	return new GcsPlayerLine(*this);
}

// ---- Building a line ----------------------------------------------------

bool UseSenderVoice(GcsLine& line, unsigned int flags)
{
	pub::SpaceObj::GetVoiceID(line.sender, line.voice);
	const VoiceInfo* info = FindVoiceInfo(line.voice);
	if (info == nullptr || !info->has(flags))
	{
		line.system = nullptr;
		return false;
	}
	return true;
}

void BeginLine(GcsLine& line, int count)
{
	line.text = GCS_TEXT_BASE + count;
	line.lines.reserve(count);
}

void AddSingleLine(GcsLine& line, unsigned int flags, const char* name)
{
	if (!UseSenderVoice(line, flags))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(line, 1);
	line.add_line(GetLineVariant(name, "-", line.voice));
}

// ---- Voice line variants ------------------------------------------------

TString<64> GetLineVariant(const char* line, const char* suffix, unsigned int voice)
{
	TString<64> variant;
	GetLineVariant(line, suffix, voice, variant);
	return variant;
}

int GetLineVariant(const char* line, const char* suffix, unsigned int voice, TString<64>& variant)
{
	TString<64> format;
	format.format("%s_%%02d%%s", line);

	int result = -2;
	const VoiceInfo* info = FindVoiceInfo(voice);
	if (info != nullptr)
	{
		const int count = info->get_line_count(pub::GetNicknameId(line));
		if (count > 0)
		{
			variant.format(format, PickVariant(count), suffix);
			return 0;
		}
		result = -3;
	}

	variant = nullptr;
	return result;
}

// ---- Message id prefixes ------------------------------------------------

int GetBasePrefix(unsigned int base, TString<64>& prefix)
{
	const BaseInfo* info = FindBaseInfo(base);
	if (info == nullptr)
	{
		return -4;
	}
	prefix = info->GetMsgIdPrefix();
	return 0;
}

int GetFactionPrefix(unsigned int faction, TString<64>& prefix)
{
	const FactionProps* info = FindFactionProps(faction);
	if (info == nullptr)
	{
		return -4;
	}
	prefix = info->GetMsgIdPrefix();
	return 0;
}

TString<64> GetFactionLine(ObjDistance* npc)
{
	TString<64> line;
	if (GetFactionPrefix(npc->rep->get_affiliation(), line) != 0)
	{
		line = "gcs_refer_faction_player";
	}
	line += "_short";
	return line;
}

TString<64> GetDestinationLine(unsigned int object)
{
	TString<64> line;
	unsigned int base;
	pub::SpaceObj::GetDockingTarget(object, base);
	if (base != 0)
	{
		GetBasePrefix(base, line);
	}
	else
	{
		unsigned int type;
		pub::SpaceObj::GetType(object, type);
		if (!(type & OBJ_GATES))
		{
			return line;
		}

		unsigned int system, gate;
		pub::SpaceObj::GetJumpTarget(object, system, gate);
		pub::TranslateSystemToMsgIdPrefix(system, line);
	}

	line += "-";
	return line;
}

TString<64> GetShipLine(NpcDirectives* npc)
{
	TString<64> line;
	pub::TranslateShipToMsgIdPrefix(npc->ship_arch, line);
	return line;
}

TString<64> GetSystemLine(unsigned int system)
{
	TString<64> line;
	pub::TranslateSystemToMsgIdPrefix(system, line);
	line += "-";
	return line;
}

TString<64> GetGoodLine(unsigned int good)
{
	TString<64> line;
	pub::TranslateGoodToMsgIdPrefix(good, line);
	return line;
}

// ---- Line texts ---------------------------------------------------------

TString<64> NumberLine(const char* line, bool plural, const char* suffix)
{
	TString<64> text;
	text.format("%s%s%s", line, plural ? "_p" : "_s", suffix);
	return text;
}

TString<64> NumberText(int number, const char* suffix)
{
	TString<64> line;
	line.format("gcs_misc_number_%d%s", number, suffix);
	return line;
}

TString<64> DockTypeLine(int dock_type, const char* suffix)
{
	TString<64> line;
	switch (dock_type)
	{
	case TERMINAL_BERTH:
		line.format("gcs_dockrequest_todock%s", suffix);
		break;

	case TERMINAL_MOOR_SMALL:
	case TERMINAL_MOOR_MEDIUM:
	case TERMINAL_MOOR_LARGE:
		line.format("gcs_dockrequest_tomoor%s", suffix);
		break;

	case TERMINAL_RING:
		line.format("gcs_dockrequest_toland%s", suffix);
		break;
	}
	return line;
}

TString<64> DockClearLine(int dock_type, unsigned int voice)
{
	const char* line = "";
	switch (dock_type)
	{
	case TERMINAL_BERTH:
		line = "gcs_docklaunch_clear_berth";
		break;

	case TERMINAL_MOOR_SMALL:
	case TERMINAL_MOOR_MEDIUM:
	case TERMINAL_MOOR_LARGE:
		line = "gcs_docklaunch_clear_moor";
		break;

	case TERMINAL_RING:
		line = "gcs_docklaunch_clear_ring";
		break;
	}
	return GetLineVariant(line, "-", voice);
}

TString<64> FleeReasonLine(int reason, unsigned int voice)
{
	switch (reason)
	{
	case 0:
		return GetLineVariant("gcs_combat_fleereason_tough", "-", voice);

	case 2:
		return GetLineVariant("gcs_combat_fleereason_damaged", "-", voice);

	case 3:
		return GetLineVariant("gcs_combat_fleereason_noweapons", "-", voice);

	default:
		return GetLineVariant("gcs_combat_fleereason_other", "-", voice);
	}
}

TString<64> HealthLine(unsigned int ship, unsigned int voice)
{
	float health;
	pub::SpaceObj::GetRelativeHealth(ship, health);
	if (health < 0.3)
	{
		return GetLineVariant("gcs_fidget_saystatus_damagelarge", "-", voice);
	}
	if (health < 0.75)
	{
		return GetLineVariant("gcs_fidget_saystatus_damagemedium", "-", voice);
	}
	if (health < 1.0)
	{
		return GetLineVariant("gcs_fidget_saystatus_damagesmall", "-", voice);
	}
	return GetLineVariant("gcs_fidget_saystatus_damagenone", "-", voice);
}

// ---- Call signs and numbers ---------------------------------------------

// A ship that is no NPC ship (is_npc_ship) is a player's: its designation is
// always 01, its wing number comes from its client and its number in the
// wing is 1.
TString<64> GetCallSignLine(int part, NpcDirectives* ship, const char* suffix)
{
	NpcShip* npc = ship->is_npc_ship() ? static_cast<NpcShip*>(ship) : nullptr;
	TString<64> line;
	switch (part)
	{
	case CALLSIGN_KIND:
		if (npc != nullptr)
		{
			switch (npc->get_behavior_type())
			{
			case MB_TRADE:
				line = InGroup(npc) ? "gcs_dhail_mbid_traders" : "gcs_dhail_mbid_trader";
				AddLegality(line, npc);
				break;

			case MB_PATROL_PATH:
			case MB_WANDER:
			case MB_PATROL_GUIDE:
				line = InGroup(npc) ? "gcs_dhail_mbid_patrollers" : "gcs_dhail_mbid_patrol";
				AddLegality(line, npc);
				break;
			}
		}
		break;

	case CALLSIGN_DESIGNATION:
		if (npc != nullptr)
		{
			int designation;
			if (npc->get_ship_rep()->get_first_name(designation))
			{
				line.format("gcs_refer_formationdesig_%02d", designation - FORMATION_DESIGNATION_BASE);
			}
		}
		else
		{
			line = "gcs_refer_formationdesig_01";
		}
		break;

	case CALLSIGN_WING:
		if (npc != nullptr)
		{
			int number;
			if (npc->get_ship_rep()->get_last_name(number))
			{
				if (suffix != nullptr)
				{
					line.format("gcs_misc_number_%d%s", number, suffix);
				}
				else
				{
					line.format("gcs_misc_number_%d", number);
				}
			}
		}
		else
		{
			const MPlayer* player = FindPlayerByShip(ship->get_id());
			if (player != nullptr)
			{
				line.format("gcs_misc_number_%d", (player->get_client() - 1) % 20 + 1);
			}
		}
		break;

	case CALLSIGN_NUMBER:
		if (npc != nullptr)
		{
			// As shipped: the number is used whether the reputation has one
			// or not.
			int number;
			npc->get_ship_rep()->get_wing_number(number);
			line.format("gcs_misc_number_%d-", number);
		}
		else
		{
			line.format("gcs_misc_number_%d-", 1);
		}
		break;
	}
	return line;
}

void GetNumberLines(int number, const char* suffix, std::vector<TString<64>>& lines)
{
	lines.reserve(3);

	if (number == 0)
	{
		lines.push_back(NumberText(number, suffix));
		return;
	}

	for (bool last = true; number > 0; number /= 10)
	{
		TString<64> line;
		line.format("gcs_misc_number_%d", number % 10);
		if (last)
		{
			line += suffix;
			last = false;
		}
		lines.insert(lines.begin(), line);
	}
}

// ---- Behaviours ---------------------------------------------------------

void GetRoute(NpcShip* npc, unsigned int& home, unsigned int& destination)
{
	BaseInfo* home_base;
	BaseInfo* destination_base;
	npc->get_behavior()->get_route(home, destination, &home_base, &destination_base);
}

int GetWaypointsLeft(NpcShip* npc)
{
	return static_cast<RouteBehavior*>(npc->get_behavior())->get_waypoints_left();
}
