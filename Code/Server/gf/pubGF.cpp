#include <Common/CharPlaceInfo.h>
#include <Common/CostumeDescriptions.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/RtcSlider.h>
#include <Common/SetpointProperties.h>
#include <Common/Universe.h>
#include <Common/accessory.h>
#include <Common/bodypart.h>

#include "ServerInternal.h"
#include "gf/BaseDB.h"

/*
 * pubGF.cpp
 *
 * The base API of the content (pub::GF, pub::Market): the bases and rooms by
 * nickname, the characters, script behaviours, mission vendor offers, news
 * and ambient scripts of the bases (kept by gf/BaseDB.cpp), the character
 * placements of a room, the costumes, and the market of a base.
 */

namespace
{
	// The base GetBasePosition found last, and where it is.
	struct BasePosition
	{
		unsigned int base = 0;
		Vector position = Vector(0.0f, 0.0f, 0.0f);
	};

	BasePosition lastPosition;

	// A character placement of a room (null for a room that does not exist -
	// reported - or an index out of range).
	const CharPlaceInfo* FindPlacement(unsigned int location, int index)
	{
		const BaseRoom* room = BaseDB::get()->get_room(location);
		return room != nullptr ? room->get_placement(index) : nullptr;
	}
}

unsigned int pub::GF::FindBase(const char* nickname)
{
	return CreateID(nickname);
}

unsigned int pub::GF::FindLocation(unsigned int base, const char* nickname)
{
	return MakeLocationID(base, nickname);
}

unsigned int pub::GF::GetSpaceflightLocation()
{
	return SpaceflightLocationID.id;
}

int pub::GF::GetBasePosition(const unsigned int& system, const unsigned int& base, Vector& position)
{
	if ((base & 0x3FFFFFFF) == 0 || (system & 0x3FFFFFFF) == 0)
	{
		return -2;
	}

	if (base == lastPosition.base)
	{
		position = lastPosition.position;
		return 0;
	}

	// The object of the system the base docks with. (A system that does not
	// exist is not found; the shipped server crashed.)
	const Universe::ISystem* info = Universe::get_system(system);
	if (info == nullptr)
	{
		return -2;
	}

	const int count = info->get_object_count();
	for (int i = 0; i < count; i++)
	{
		Universe::ISystem::Object object = {};
		if (info->get_object(i, object) && object.dockWith == base)
		{
			lastPosition.base = base;
			lastPosition.position = object.position;
			position = object.position;
			return 0;
		}
	}
	return -2;
}

void pub::GF::GetCostumeByID(int id, Costume& costume)
{
	GetCostumeDescriptions()->get_costume(id, costume);
}

int pub::GF::GetBodyPart(const char* name, int kind)
{
	const bodypart* part = GetCostumeDescriptions()->find_bodypart(kind, name);
	if (part == nullptr)
	{
		SERVER_ERROR("Cannot find bodypart %s\n", name);
		return 0;
	}
	return static_cast<int>(part->id);
}

int pub::GF::GetAccessory(const char* name)
{
	const accessory* part = GetCostumeDescriptions()->find_accessory(name);
	if (part == nullptr)
	{
		SERVER_ERROR("Cannot find accessory %s\n", name);
		return 0;
	}
	return static_cast<int>(part->id);
}

int pub::GF::GetCostumeSkeletonGender(const Costume& costume, int& gender)
{
	gender = GetCostumeDescriptions()->get_costume_gender(costume);
	return 0;
}

unsigned int pub::GF::CharacterCreate(const CharacterDescription& description)
{
	CharacterProperties properties;
	properties.init(description);
	return BaseDB::get()->add_character(properties, description.client);
}

void pub::GF::CharacterDestroy(unsigned int* character)
{
	if ((*character & 0x3FFFFFFF) != 0)
	{
		BaseDB::get()->remove_character(*character);
		*character = 0;
	}
}

void pub::GF::CharacterSetBehavior(unsigned int character, unsigned long behavior)
{
	BaseDB::get()->set_character_behavior(character, behavior);
}

unsigned long pub::GF::CharacterBehaviorCreate(const CharacterBehaviorDescription& description)
{
	ScriptBehavior behavior;
	behavior.init(description);
	return BaseDB::get()->add_behavior(behavior, description.client);
}

void pub::GF::CharacterBehaviorDestroy(unsigned long* behavior)
{
	if (*behavior != static_cast<unsigned long>(-1))
	{
		BaseDB::get()->remove_behavior(*behavior);
		*behavior = static_cast<unsigned long>(-1);
	}
}

unsigned long pub::GF::AmbientScriptCreate(const AmbientScriptDescription& description)
{
	AmbientScriptProperties properties;
	properties.init(description);
	return BaseDB::get()->add_ambient(properties, description.client);
}

void pub::GF::AmbientScriptDestroy(unsigned long* script)
{
	if (*script != static_cast<unsigned long>(-1))
	{
		BaseDB::get()->remove_ambient(*script);
		*script = static_cast<unsigned long>(-1);
	}
}

unsigned long pub::GF::MissionVendorOfferCreate(const MissionVendorOfferDescription& description)
{
	MissionVendorProperties properties;
	properties.init(description);
	return BaseDB::get()->add_mission(properties, description.client);
}

void pub::GF::MissionVendorOfferDestroy(unsigned long* offer)
{
	if (*offer != static_cast<unsigned long>(-1))
	{
		BaseDB::get()->remove_mission(*offer);
		*offer = static_cast<unsigned long>(-1);
	}
}

int pub::GF::GetMissionVendorOfferCount(unsigned int base, unsigned int client)
{
	return BaseDB::get()->get_mission_count(base, client);
}

void pub::GF::MissionVendorAcceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client)
{
	BaseDB::get()->mission_acceptance(mission, accepted, text, client);
}

int pub::GF::ReportWhyMissionVendorEmpty(unsigned int client, MVEmptyReason reason)
{
	pClient->Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(client, reason);
	return 0;
}

unsigned long pub::GF::NewsBroadcastCreate(const NewsBroadcastDescription& description)
{
	NewsBroadcastProperties properties;
	properties.init(description);
	return BaseDB::get()->add_news(properties, description.client);
}

void pub::GF::NewsBroadcastDestroy(unsigned long* news)
{
	if (*news != static_cast<unsigned long>(-1))
	{
		BaseDB::get()->remove_news(*news);
		*news = static_cast<unsigned long>(-1);
	}
}

int pub::GF::GetNumCharacterPlacements(unsigned int location)
{
	const BaseRoom* room = BaseDB::get()->get_room(location);
	return room != nullptr ? room->get_placement_count() : 0;
}

int pub::GF::GetCharacterPlacementByName(unsigned int location, const char* name, int& index)
{
	const BaseRoom* room = BaseDB::get()->get_room(location);
	if (room == nullptr)
	{
		return -2;
	}

	index = room->find_placement(name);
	return index != -1 ? 0 : -3;
}

const char* pub::GF::GetCharacterPlacementName(unsigned int location, int index)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	return placement != nullptr ? placement->name : "";
}

unsigned long pub::GF::GetCharacterPlacementOccupancy(unsigned int location, int index)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	return placement != nullptr ? placement->occupancy : 0;
}

int pub::GF::GetCharacterPlacementPosture(unsigned int location, int index, unsigned long& posture)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	if (placement == nullptr)
	{
		return -2;
	}

	posture = static_cast<unsigned long>(placement->posture);
	return 0;
}

bool pub::GF::GetCharacterPlacementProperties(unsigned int location, int index, SetpointProperties* properties)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	if (placement == nullptr || placement->name == nullptr)
	{
		return false;
	}

	properties->extract_from_name(placement->name);
	return properties->valid;
}

// As shipped, a placement of a room that does not exist counts as a normal
// one.
bool pub::GF::IsCharacterPlacementNormal(unsigned int location, int index)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	return (placement != nullptr ? placement->type : 0) == 0;
}

bool pub::GF::IsCharacterPlacementSpecial(unsigned int location, int index)
{
	const CharPlaceInfo* placement = FindPlacement(location, index);
	return (placement != nullptr ? placement->type : 0) == 1;
}

unsigned int pub::GF::GetCharacterOnPlacement(unsigned int location, unsigned int client, int index)
{
	const BaseRoom* room = BaseDB::get()->get_room(location);
	return room != nullptr ? room->get_character_on_placement(client, index) : 0;
}

const char* pub::GF::FormCharacterPlacementName(const SetpointProperties* properties)
{
	return properties->combine_to_name();
}

void pub::GF::EnumerateCharacterPlacementIni(unsigned int location, void (*callback)(int index, INI_Reader* ini, void* context),
	void* context)
{
	const BaseRoom* room = BaseDB::get()->get_room(location);
	if (room != nullptr)
	{
		room->enumerate_placements(callback, context);
	}
}

float pub::GF::GetRtcPerformanceSlider()
{
	// The multiplayer server has no client options.
	return IsMPServer() ? 1.0f : RtcSlider::get_slider();
}

//-----------------------------------------------------------------------------
// pub::Market
//-----------------------------------------------------------------------------

namespace
{
	// The base of a market request (null for a bad id or a base that does not
	// exist - reported).
	BaseInfo* FindMarket(unsigned int base)
	{
		return (base & 0x3FFFFFFF) != 0 ? BaseDB::get()->get_base(base) : nullptr;
	}
}

int pub::Market::GetMinInventory(unsigned int base, unsigned int good, int& minimum)
{
	BaseInfo* info = (good & 0x3FFFFFFF) != 0 ? FindMarket(base) : nullptr;
	if (info == nullptr)
	{
		return -4;
	}

	minimum = info->get_min_inventory(good);
	return 0;
}

int pub::Market::GetPrice(unsigned int base, unsigned int good, float& price)
{
	BaseInfo* info = (good & 0x3FFFFFFF) != 0 ? FindMarket(base) : nullptr;
	if (info == nullptr)
	{
		return -4;
	}

	price = info->get_price(good);
	return 0;
}

int pub::Market::GetNominalPrice(unsigned int good, float& price)
{
	const GoodInfo* info = (good & 0x3FFFFFFF) != 0 ? GoodList::find_by_id(good) : nullptr;
	if (info == nullptr)
	{
		return -4;
	}

	price = info->price;
	return 0;
}

int pub::Market::GetGoodJumpDist(unsigned int good, unsigned int& distance)
{
	const GoodInfo* info = GoodList::find_by_id(good);
	if (info == nullptr)
	{
		return -4;
	}

	distance = info->jumpDist;
	return 0;
}

int pub::Market::IsGoodInDemand(unsigned int base, unsigned int good, bool& in_demand)
{
	in_demand = false;

	BaseInfo* info = (good & 0x3FFFFFFF) != 0 ? FindMarket(base) : nullptr;
	if (info == nullptr)
	{
		return -4;
	}

	in_demand = info->is_in_demand(good);
	return 0;
}

int pub::Market::GetNumCommoditiesForSale(unsigned int base, int* count)
{
	*count = 0;

	BaseInfo* info = FindMarket(base);
	if (info == nullptr)
	{
		return -4;
	}

	*count = info->get_num_for_sale();
	return 0;
}

int pub::Market::GetCommoditiesForSale(unsigned int base, unsigned int* const goods, int* count)
{
	BaseInfo* info = FindMarket(base);
	if (info == nullptr)
	{
		return -4;
	}

	info->get_for_sale(goods, count);
	return 0;
}

int pub::Market::GetNumCommoditiesInDemand(unsigned int base, int* count)
{
	*count = 0;

	BaseInfo* info = FindMarket(base);
	if (info == nullptr)
	{
		return -4;
	}

	*count = info->get_num_in_demand();
	return 0;
}

int pub::Market::GetCommoditiesInDemand(unsigned int base, unsigned int* const goods, int* count)
{
	BaseInfo* info = FindMarket(base);
	if (info == nullptr)
	{
		return -4;
	}

	info->get_in_demand(goods, count);
	return 0;
}
