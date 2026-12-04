#include <stdio.h>
#include <wchar.h>

#include <algorithm>
#include <list>
#include <map>
#include <vector>

#include <Core/Utf16.h>

#include "Common.h"
#include "CommonInternal.h"
#include "FmtStr.h"
#include "INI_Reader.h"
#include "ISave.h"
#include "Reputation.h"
#include "StaticVibes.h"
#include "TString.h"

/*
 * Reputation.cpp
 *
 * The reputations of the game:
 *
 * - the groups (factions) by id (MakeId of the nickname), from the [Group]
 *   blocks of initialworld.ini (Startup), and how they feel about each other,
 *   from a save game (LoadFeelings, written back by Save) or from the server
 *   (set, affect_relation);
 *
 * - the vibes, the reputation of every object by vibe id: an affiliation (a
 *   group), names, a rank, its own feelings towards groups (a player's
 *   reputation) and offsets of its attitude towards single other vibes
 *   (AdjustAttitude). The vibes of the solars are "static": the universe
 *   loads them between BeginStaticVibes and EndStaticVibes, and they are
 *   looked up by binary search afterwards. All others are "dynamic".
 *
 * A player's affiliation follows his feelings; the server reports the
 * clients whose affiliation changed (GetChangedAffiliationClientMap).
 *
 * The functions return 0 on success, -1 for no such group or an invalid vibe
 * id, -2 for no such vibe or no such second group, -3 when the group (of the
 * vibe) is not known.
 */

using Reputation::MAX_REPUTATION;
using Reputation::MIN_REPUTATION;
using Reputation::NEUTRAL_REPUTATION;

namespace
{
	// A group: its nickname, its names (string resources) and its feelings
	// towards the other groups by id.
	struct RepGroup
	{
		TString<16> nickname;
		unsigned int name = 0;
		unsigned int infoCard = 0;
		unsigned int shortName = 0;
		std::map<unsigned int, float> feelings;
	};

	// An offset of a vibe's attitude towards one other vibe.
	struct Adjustment
	{
		int vibe;
		float offset;
	};

	// A vibe's own feeling towards a group.
	typedef std::pair<unsigned int, float> Feeling;

	// The reputation of an object.
	struct VibeInfo
	{
		VibeInfo() = default;

		VibeInfo(const VibeInfo& other)
		{
			*this = other;
		}

		// As shipped: the other vibe's adjustments are added in front of this
		// one's (in reverse order), not put in their place.
		VibeInfo& operator=(const VibeInfo& other)
		{
			affiliation = other.affiliation;
			group = other.group;
			client = other.client;
			for (const Adjustment& adjustment : other.adjustments)
			{
				adjustments.push_front(adjustment);
			}
			rank = other.rank;
			relations = other.relations;
			firstName = other.firstName;
			secondName = other.secondName;
			playerAttitude = other.playerAttitude;
			infoCard = other.infoCard;
			wcsncpy(AsWide(name), AsWide(other.name), NAME_LENGTH);
			name[NAME_LENGTH] = 0;
			return *this;
		}

		void SetName(const unsigned short* text)
		{
			wcsncpy(AsWide(name), AsWide(text), NAME_LENGTH);
			name[NAME_LENGTH] = 0;
		}

		// A player's vibe: the feelings of its group do not count.
		bool IsPlayer() const
		{
			return client != 0;
		}

		// The vibe's own feelings towards a group (0 for none).
		float FeelingsTowards(unsigned int towards) const
		{
			if (towards != static_cast<unsigned int>(-1))
			{
				for (const Feeling& relation : relations)
				{
					if (relation.first == towards)
					{
						return relation.second;
					}
				}
			}
			return 0.0f;
		}

		void SetRelation(unsigned int towards, float feelings)
		{
			for (Feeling& relation : relations)
			{
				if (relation.first == towards)
				{
					relation.second = feelings;
					return;
				}
			}
			relations.push_back(Feeling(towards, feelings));
		}

		void RemoveAdjustments(int vibe)
		{
			adjustments.remove_if([vibe](const Adjustment& adjustment)
			{
				return adjustment.vibe == vibe;
			});
		}

		Adjustment* FindAdjustment(int vibe)
		{
			for (Adjustment& adjustment : adjustments)
			{
				if (adjustment.vibe == vibe)
				{
					return &adjustment;
				}
			}
			return nullptr;
		}

		void UpdateAffiliation();

		static const int NAME_LENGTH = 23;

		int affiliation = -1;				// the group (-1: none)
		float playerAttitude = 0.0f;		// on a client: the attitude towards the player
		unsigned int client = 0;			// a player's client (0: not a player)
		const RepGroup* group = nullptr;	// the affiliation's group (none for players)
		FmtStr firstName;
		FmtStr secondName;
		unsigned int infoCard = 0;
		unsigned short name[NAME_LENGTH + 1] = {};
		unsigned int rank = 0;
		std::vector<Feeling> relations;		// the vibe's own feelings
		std::list<Adjustment> adjustments;	// the one found first counts
	};

	// A static vibe and its id.
	struct StaticVibe
	{
		int id;
		VibeInfo vibe;
	};

	// The step an attitude is rounded to, and what counts as no attitude.
	const double ATTITUDE_STEP = 0.01;
	const double ATTITUDE_SCALE = 1.0 / ATTITUDE_STEP;
	const double ATTITUDE_HALF_STEP = 0.5 / ATTITUDE_SCALE;
	const double ATTITUDE_EPSILON = 1e-8;

	// The feelings a player's affiliation needs to keep it, and the feelings
	// that make a group the new one.
	const float AFFILIATION_KEEP = 0.65f;
	const float AFFILIATION_TAKE = 0.9f;

	// The groups of the story (the factions the story moves the player
	// between); a player's affiliation never moves to them by itself.
	const char* const STORY_FACTION_NAMES[] =
	{
		"fc_ln_grp", "fc_kn_grp", "fc_rn_grp", "fc_n_grp", "fc_or_grp", "fc_f_grp", "fc_q_grp", "fc_ouk_grp", "fc_uk_grp",
	};

	std::map<unsigned int, RepGroup> Groups;
	std::vector<unsigned int> StoryFactions;

	// Client id -> the affiliation the player had before the server changed
	// it. The server reads it through GetChangedAffiliationClientMap.
	std::map<unsigned int, unsigned int> ChangedAffiliations;

	std::map<int, VibeInfo> DynamicVibes;

	// While they load, the static vibes are in the order they come; then
	// sorted by id.
	std::vector<StaticVibe> StaticVibes;
	bool StaticVibesLoading = false;

	float ClampFeelings(float feelings)
	{
		return (std::max)(MIN_REPUTATION, (std::min)(MAX_REPUTATION, feelings));
	}

	// An attitude rounded to ATTITUDE_STEP (away from 0; within
	// ATTITUDE_EPSILON of 0 it is 0).
	float RoundAttitude(float attitude)
	{
		if (attitude < -ATTITUDE_EPSILON)
		{
			return static_cast<float>(static_cast<int>((attitude - ATTITUDE_HALF_STEP) * ATTITUDE_SCALE) / ATTITUDE_SCALE -
				ATTITUDE_EPSILON);
		}
		if (attitude > ATTITUDE_EPSILON)
		{
			return static_cast<float>(static_cast<int>((attitude + ATTITUDE_HALF_STEP) * ATTITUDE_SCALE) / ATTITUDE_SCALE +
				ATTITUDE_EPSILON);
		}
		return 0.0f;
	}

	// The feelings of a group towards another one: 1 for itself, 0 without a
	// group or for no group; unchanged when the group has no feelings for the
	// other one.
	void GetGroupFeelings(const RepGroup* group, unsigned int id, unsigned int other, float& feelings)
	{
		if (group == nullptr || other == static_cast<unsigned int>(-1))
		{
			feelings = 0.0f;
		}
		else if (id == other)
		{
			feelings = 1.0f;
		}
		else
		{
			const auto it = group->feelings.find(other);
			if (it != group->feelings.end())
			{
				feelings = it->second;
			}
		}
	}

	VibeInfo* FindStaticVibe(int id)
	{
		if (StaticVibesLoading)
		{
			for (StaticVibe& entry : StaticVibes)
			{
				if (entry.id == id)
				{
					return &entry.vibe;
				}
			}
			return nullptr;
		}

		const auto it = std::lower_bound(StaticVibes.begin(), StaticVibes.end(), id, [](const StaticVibe& entry, int key)
		{
			return entry.id < key;
		});
		return it != StaticVibes.end() && it->id == id ? &it->vibe : nullptr;
	}

	// The vibe of an id: a dynamic one, else a static one.
	VibeInfo* GetVibe(int id)
	{
		const auto it = DynamicVibes.find(id);
		if (it != DynamicVibes.end())
		{
			return &it->second;
		}
		return FindStaticVibe(id);
	}

	// The attitude of 'from' towards 'to' (whose vibe id is 'toID'): what
	// from's group feels about to's group, what 'to' feels about from's group
	// and from's adjustment for 'to'. A client of a server only knows the
	// attitude towards the player.
	float Attitude(const VibeInfo& from, const VibeInfo& to, int toID)
	{
		if (!SinglePlayer() && !IsMPServer())
		{
			return from.playerAttitude;
		}

		float feelings = 0.0f;
		GetGroupFeelings(from.group, from.affiliation, to.affiliation, feelings);

		float attitude = to.IsPlayer() ? 0.0f : feelings;
		attitude += to.FeelingsTowards(from.affiliation);
		for (const Adjustment& adjustment : from.adjustments)
		{
			if (adjustment.vibe == toID)
			{
				attitude += adjustment.offset;
				break;
			}
		}
		return attitude;
	}

	// The attitude of 'from' towards 'to' and, when 'back' is given, of 'to'
	// towards 'from'; each clamped and rounded.
	int AttitudeTowards(int from, int to, float& attitude, float* back)
	{
		attitude = NEUTRAL_REPUTATION;

		VibeInfo* a = GetVibe(from);
		if (a == nullptr)
		{
			return -2;
		}
		VibeInfo* b = GetVibe(to);
		if (b == nullptr)
		{
			return -3;
		}

		attitude = RoundAttitude(ClampFeelings(Attitude(*a, *b, to)));
		if (back != nullptr)
		{
			*back = RoundAttitude(ClampFeelings(Attitude(*b, *a, from)));
		}
		return 0;
	}

	// What GetGroupFeelingsTowards gives, as a value.
	float GroupFeelingsTowards(int id, unsigned int group)
	{
		float feelings = NEUTRAL_REPUTATION;
		Reputation::Vibe::GetGroupFeelingsTowards(id, group, feelings);
		return feelings;
	}
}

// A player's affiliation follows his feelings: the group he likes most (above
// AFFILIATION_TAKE, not a group of the story), unless he still likes his own
// enough.
void VibeInfo::UpdateAffiliation()
{
	if (client == 0)
	{
		return;
	}

	int bestGroup = -1;
	float best = AFFILIATION_TAKE;
	for (const Feeling& relation : relations)
	{
		if (relation.first == static_cast<unsigned int>(affiliation) && relation.second > AFFILIATION_KEEP)
		{
			return;
		}
		if (relation.second > best && !Reputation::IsStoryFaction(relation.first))
		{
			bestGroup = relation.first;
			best = relation.second;
		}
	}

	if (bestGroup != affiliation)
	{
		const int old = affiliation;
		affiliation = bestGroup;
		if (!SinglePlayer())
		{
			ChangedAffiliations[client] = old;
		}
		group = nullptr;
	}
}

//-----------------------------------------------------------------------------
// The groups
//-----------------------------------------------------------------------------

std::map<unsigned int, unsigned int>* Reputation::GetChangedAffiliationClientMap()
{
	if (ChangedAffiliations.size() == 0)
	{
		return nullptr;
	}
	return &ChangedAffiliations;
}

void Reputation::Shutdown()
{
	Groups.clear();
}

// The [Group] blocks: nickname, ids_name, then ids_info and ids_short_name
// when they come in this order.
bool Reputation::Startup(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return false;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("Group"))
		{
			continue;
		}

		TString<16> nickname;
		ini.read_value();
		nickname = ini.get_value_string();

		RepGroup& group = Groups[MakeId(nickname)];
		group.nickname = nickname;
		ini.read_value();
		group.name = static_cast<unsigned int>(ini.get_value_float(0));
		ini.read_value();
		group.infoCard = ini.is_value("ids_info") ? static_cast<unsigned int>(ini.get_value_float(0)) : 0;
		ini.read_value();
		group.shortName = ini.is_value("ids_short_name") ? static_cast<unsigned int>(ini.get_value_float(0)) : 0;
	}
	return true;
}

// The groups' feelings into a save game: "rep = feelings, other group".
void Reputation::Save(ISave* save)
{
	for (auto& entry : Groups)
	{
		const RepGroup& group = entry.second;
		save->write_header("Group");
		save->write_string("nickname", group.nickname);
		for (const auto& feeling : group.feelings)
		{
			// (The shipped code does not check that the other group is
			// known: LoadFeelings takes feelings towards any group.)
			const auto other = Groups.find(feeling.first);
			char buffer[256];
			sprintf(buffer, "%g", feeling.second);
			LegacyExponent(buffer);
			strcat(buffer, ", ");
			strcat(buffer, other != Groups.end() ? static_cast<const char*>(other->second.nickname) : "");
			save->write_string("rep", buffer);
		}
	}
}

// The groups' feelings from a save game.
void Reputation::LoadFeelings(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("Group"))
		{
			continue;
		}

		TString<16> nickname;
		ini.read_value();
		nickname = ini.get_value_string();

		// (The shipped code does not check that the group is known.)
		const auto it = Groups.find(MakeId(nickname));
		if (it == Groups.end())
		{
			continue;
		}
		RepGroup& group = it->second;

		int count = 0;
		while (ini.read_value())
		{
			if (ini.is_value("rep"))
			{
				count++;
				TString<16> other;
				other = ini.get_value_string(1);
				group.feelings.insert(std::pair<const unsigned int, float>(MakeId(other), static_cast<float>(ini.value_num(0))));
			}
		}

		if (count == 0)
		{
			COMMON_ERROR("FACTION: save game has corrupted reputation data for group %s, please re-create the savegame",
				static_cast<const char*>(group.nickname));
		}
	}
}

void Reputation::FreeFeelings()
{
	for (auto& entry : Groups)
	{
		entry.second.feelings.clear();
	}
}

// Sets a group's feelings (the group is added when it is not known).
void Reputation::set(const TString<16>& nickname, Relation* const relations, unsigned int count)
{
	RepGroup& group = Groups[MakeId(nickname)];
	group.feelings.clear();

	for (unsigned int i = 0; i < count; i++)
	{
		group.feelings.insert(std::pair<const unsigned int, float>(relations[i].group, relations[i].feelings));
	}
}

// The id of a group's nickname (-1 for none).
unsigned int Reputation::get_id(const TString<16>& nickname)
{
	if (nickname.len != 0)
	{
		const auto it = Groups.find(MakeId(nickname));
		if (it != Groups.end())
		{
			return it->first;
		}
	}
	return static_cast<unsigned int>(-1);
}

int Reputation::get_nickname(TString<16>& nickname, const unsigned int& id)
{
	const auto it = Groups.find(id);
	if (it == Groups.end())
	{
		return -1;
	}
	nickname = it->second.nickname;
	return 0;
}

unsigned int Reputation::get_name(unsigned int id)
{
	const auto it = Groups.find(id);
	return it != Groups.end() ? it->second.name : 0;
}

unsigned int Reputation::get_short_name(unsigned int id)
{
	const auto it = Groups.find(id);
	return it != Groups.end() ? it->second.shortName : 0;
}

unsigned int Reputation::get_info_card(unsigned int id)
{
	const auto it = Groups.find(id);
	return it != Groups.end() ? it->second.infoCard : 0;
}

unsigned int Reputation::group_count()
{
	return static_cast<unsigned int>(Groups.size());
}

void Reputation::enumerate(RepGroupCB* callback)
{
	for (const auto& entry : Groups)
	{
		if (!callback->process(entry.first))
		{
			break;
		}
	}
}

// The feelings of group 'from' towards group 'to'. No group on either side
// feels 0.
int Reputation::get_feelings_towards(unsigned int from, unsigned int to, float& feelings)
{
	if (from == static_cast<unsigned int>(-1) || to == static_cast<unsigned int>(-1))
	{
		feelings = 0.0f;
		return 0;
	}

	const auto it = Groups.find(from);
	if (it == Groups.end())
	{
		return -1;
	}
	if (Groups.find(to) == Groups.end())
	{
		return -2;
	}
	feelings = 0.0f;
	GetGroupFeelings(&it->second, from, to, feelings);
	return 0;
}

// Changes the feelings of group 'from' towards group 'to' (clamped).
int Reputation::affect_relation(const unsigned int& from, const unsigned int& to, float change)
{
	const auto it = Groups.find(from);
	if (it == Groups.end())
	{
		return -1;
	}

	std::map<unsigned int, float>& feelings = it->second.feelings;
	const auto feeling = feelings.find(to);
	if (feeling != feelings.end())
	{
		feeling->second = ClampFeelings(feeling->second + change);
		return 0;
	}
	if (Groups.find(to) == Groups.end())
	{
		return -2;
	}
	feelings.insert(std::pair<const unsigned int, float>(to, ClampFeelings(change)));
	return 0;
}

bool Reputation::IsStoryFaction(unsigned int group)
{
	if (StoryFactions.empty())
	{
		for (const char* name : STORY_FACTION_NAMES)
		{
			StoryFactions.push_back(MakeId(name));
		}
	}
	return std::find(StoryFactions.begin(), StoryFactions.end(), group) != StoryFactions.end();
}

//-----------------------------------------------------------------------------
// The static vibes
//-----------------------------------------------------------------------------

void Reputation::BeginStaticVibes()
{
	StaticVibesLoading = true;
	StaticVibes.reserve(4096);
}

void Reputation::EndStaticVibes()
{
	StaticVibesLoading = false;
	std::sort(StaticVibes.begin(), StaticVibes.end(), [](const StaticVibe& a, const StaticVibe& b)
	{
		return a.id < b.id;
	});
}

void Reputation::FreeStaticVibes()
{
	StaticVibes.clear();
}

//-----------------------------------------------------------------------------
// The vibes
//-----------------------------------------------------------------------------

// Forgets the dynamic vibes (and the static vibes' adjustments towards them).
void Reputation::Vibe::FreeDynamic()
{
	for (const auto& entry : DynamicVibes)
	{
		for (StaticVibe& staticVibe : StaticVibes)
		{
			staticVibe.vibe.RemoveAdjustments(entry.first);
		}
	}
	DynamicVibes.clear();
}

bool Reputation::Vibe::Verify(int id)
{
	return GetVibe(id) != nullptr;
}

// A new vibe: a static one while the static vibes load, else a dynamic one.
// A vibe of that id already there is reset (as shipped, it keeps its
// adjustments).
int Reputation::Vibe::Alloc(const int& id)
{
	if (id == -1)
	{
		return -1;
	}

	if (StaticVibesLoading)
	{
		VibeInfo* vibe = FindStaticVibe(id);
		if (vibe != nullptr)
		{
			*vibe = VibeInfo();
		}
		else
		{
			StaticVibes.push_back(StaticVibe{ id, VibeInfo() });
		}
	}
	else
	{
		DynamicVibes[id] = VibeInfo();
	}
	return 0;
}

int Reputation::Vibe::EnsureExists(const int& id)
{
	if (GetVibe(id) == nullptr)
	{
		Alloc(id);
	}
	return 0;
}

// Frees a dynamic vibe, and every vibe's adjustments towards it.
int Reputation::Vibe::Free(const int& id)
{
	if (DynamicVibes.erase(id) == 0)
	{
		return -2;
	}
	for (auto& entry : DynamicVibes)
	{
		entry.second.RemoveAdjustments(id);
	}
	for (StaticVibe& staticVibe : StaticVibes)
	{
		staticVibe.vibe.RemoveAdjustments(id);
	}
	return 0;
}

int Reputation::Vibe::Get(const int& id, unsigned int& affiliation, unsigned int& rank, unsigned char& count,
	Relation* const relations, FmtStr& firstName, FmtStr& secondName, const unsigned short*& name)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}

	affiliation = vibe->affiliation;
	rank = vibe->rank;
	count = 0;
	for (const Feeling& relation : vibe->relations)
	{
		relations[count].group = relation.first;
		relations[count].feelings = relation.second;
		count++;
	}
	firstName = vibe->firstName;
	secondName = vibe->secondName;
	name = vibe->name;
	return 0;
}

// Sets a vibe; of the feelings, those towards known groups are kept.
int Reputation::Vibe::Set(const int& id, unsigned int affiliation, unsigned int rank, unsigned char count,
	const Relation* const relations, const FmtStr& firstName, const FmtStr& secondName, const unsigned short* name)
{
	if (id == -1)
	{
		return -1;
	}
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}

	vibe->affiliation = affiliation;
	if (vibe->client == 0)
	{
		const auto it = Groups.find(affiliation);
		vibe->group = it != Groups.end() ? &it->second : nullptr;
	}
	vibe->rank = rank;

	vibe->relations.clear();
	vibe->relations.reserve(count);
	for (unsigned char i = 0; i < count; i++)
	{
		if (Groups.find(relations[i].group) != Groups.end())
		{
			vibe->relations.push_back(Feeling(relations[i].group, relations[i].feelings));
		}
	}
	vibe->firstName = firstName;
	vibe->secondName = secondName;
	vibe->SetName(name);
	vibe->UpdateAffiliation();
	return 0;
}

// The client of a player's (dynamic) vibe.
int Reputation::Vibe::SetClientID(int id, unsigned int client)
{
	const auto it = DynamicVibes.find(id);
	if (it == DynamicVibes.end())
	{
		return -2;
	}
	it->second.client = client;
	return 0;
}

unsigned int Reputation::Vibe::GetClientID(int id)
{
	const auto it = DynamicVibes.find(id);
	return it != DynamicVibes.end() ? it->second.client : 0;
}

unsigned int Reputation::Vibe::Count()
{
	return static_cast<unsigned int>(StaticVibes.size() + DynamicVibes.size());
}

// The feelings of a vibe towards a group: its group's (not for a player) and
// its own, clamped.
int Reputation::Vibe::GetGroupFeelingsTowards(const int& id, const unsigned int& group, float& feelings)
{
	feelings = NEUTRAL_REPUTATION;

	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	if (get_feelings_towards(group, vibe->affiliation, feelings) != 0)
	{
		return -3;
	}
	if (vibe->IsPlayer())
	{
		feelings = 0.0f;
	}
	feelings = ClampFeelings(feelings + vibe->FeelingsTowards(group));
	return 0;
}

int Reputation::Vibe::SetRank(const int& id, unsigned int rank)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	vibe->rank = rank;
	return 0;
}

int Reputation::Vibe::GetRank(const int& id, unsigned int& rank)
{
	rank = 0;
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	rank = vibe->rank;
	return 0;
}

int Reputation::Vibe::GetName(const int& id, FmtStr& firstName, FmtStr& secondName, const unsigned short*& name)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	firstName = vibe->firstName;
	secondName = vibe->secondName;
	name = vibe->name;
	return 0;
}

int Reputation::Vibe::SetName(const int& id, const FmtStr& firstName, const FmtStr& secondName, const unsigned short* name)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	vibe->firstName = firstName;
	vibe->secondName = secondName;
	if (name != nullptr)
	{
		vibe->SetName(name);
	}
	else
	{
		vibe->name[0] = 0;
	}
	return 0;
}

int Reputation::Vibe::GetInfocard(const int& id, unsigned int& infoCard)
{
	infoCard = 0;
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	infoCard = vibe->infoCard;
	return 0;
}

int Reputation::Vibe::SetInfocard(const int& id, unsigned int infoCard)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	vibe->infoCard = infoCard;
	return 0;
}

// Sets a vibe's affiliation. With 'notify', on a multiplayer server, the
// change is reported to the client (GetChangedAffiliationClientMap) and the
// vibe keeps no group.
int Reputation::Vibe::SetAffiliation(const int& id, unsigned int affiliation, bool notify)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	const auto it = Groups.find(affiliation);
	if (it == Groups.end())
	{
		return -3;
	}

	if (static_cast<unsigned int>(vibe->affiliation) != affiliation)
	{
		const int old = vibe->affiliation;
		vibe->affiliation = affiliation;
		if (SinglePlayer() || !notify)
		{
			vibe->group = &it->second;
		}
		else
		{
			ChangedAffiliations[vibe->client] = old;
			vibe->group = nullptr;
		}
	}
	return 0;
}

// Sets a vibe's own feelings towards a group so that its feelings towards
// the group (with those of its affiliation's group) become 'feelings'. A
// player keeps his affiliation while he likes it enough; otherwise it is
// made anew.
int Reputation::Vibe::SetGroupFeelingsTowards(const int& id, const unsigned int& group, float feelings)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}

	int result = -3;
	float groupFeelings;
	if (get_feelings_towards(group, vibe->affiliation, groupFeelings) == 0)
	{
		result = 0;
		feelings -= vibe->IsPlayer() ? 0.0f : groupFeelings;
		if (Groups.find(group) != Groups.end())
		{
			vibe->SetRelation(group, ClampFeelings(feelings));
		}
	}

	if (vibe->IsPlayer())
	{
		const unsigned int affiliation = vibe->affiliation;
		if (affiliation != static_cast<unsigned int>(-1))
		{
			// (Not 'greater than': a NaN keeps the affiliation, as shipped.)
			if (!(vibe->FeelingsTowards(affiliation) <= AFFILIATION_KEEP))
			{
				return result;
			}
			vibe->affiliation = -1;
		}
		vibe->UpdateAffiliation();
	}
	return result;
}

// The affiliation of a vibe (-1: none); with 'notPlayer', -1 for a player's
// too.
int Reputation::Vibe::GetAffiliation(const int& id, unsigned int& affiliation, bool notPlayer)
{
	affiliation = static_cast<unsigned int>(-1);
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	if (!notPlayer || !vibe->IsPlayer())
	{
		affiliation = vibe->affiliation;
	}
	return 0;
}

int Reputation::Vibe::AttitudeTowards(const int& from, const int& to, float& attitude)
{
	return ::AttitudeTowards(from, to, attitude, nullptr);
}

int Reputation::Vibe::AttitudeTowardsSymmetrical(const int& from, const int& to, float& attitude, float& back)
{
	return ::AttitudeTowards(from, to, attitude, &back);
}

// On a client: the attitude of a vibe towards the player (what the server
// says).
int Reputation::Vibe::SetAttitudeTowardsPlayer(int id, float attitude)
{
	VibeInfo* vibe = GetVibe(id);
	if (vibe == nullptr)
	{
		return -2;
	}
	vibe->playerAttitude = attitude;
	return 0;
}

// Sets from's adjustment towards 'to' so that from's attitude towards 'to'
// becomes 'attitude', relative to what to's vibe feels towards from's
// affiliation.
int Reputation::Vibe::AdjustAttitude(const int& from, const int& to, float attitude)
{
	VibeInfo* vibe = GetVibe(from);
	if (vibe == nullptr)
	{
		return -2;
	}
	if (GetVibe(to) == nullptr)
	{
		return -3;
	}

	Adjustment* adjustment = vibe->FindAdjustment(to);
	if (adjustment == nullptr)
	{
		vibe->adjustments.push_front(Adjustment{ to, 0.0f });
		adjustment = &vibe->adjustments.front();
	}

	unsigned int affiliation;
	GetAffiliation(from, affiliation, false);
	adjustment->offset = attitude - GroupFeelingsTowards(to, affiliation);
	return 0;
}
