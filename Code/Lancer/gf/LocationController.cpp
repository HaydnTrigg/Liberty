#include <stdlib.h>

#include <Common/AmbientScriptProperties.h>
#include <Common/BaseData.h>
#include <Common/BaseDataList.h>
#include <Common/CharacterProperties.h>
#include <Common/Common.h>
#include <Common/MissionVendorProperties.h>
#include <Common/NewsBroadcastProperties.h>
#include <Common/RoomData.h>
#include <Common/ScriptBehavior.h>
#include <Common/Universe.h>
#include <Server/IServer.h>

#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Main.h"
#include "cmn/Sound.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "gf/MirrorDatabase.h"
#include "gf/MissionBriefing.h"
#include "gf/NavBar.h"
#include "gf/RoomControl.h"
#include "gf/ScriptSequence.h"
#include "network/ServerConnect.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_StoryStar.h"
#include "nn/Player.h"

/*
 * gf/LocationController.cpp
 *
 * The location controller keeps an entry for each base of BaseDataList and
 * for each of its rooms (a location), with maps from their ids. What the
 * server sends of the base and of the room the player is in (missions, news,
 * characters, script behaviors, ambient scripts) and the base's market live
 * in states made when the player comes (acquire_base, acquire_room) and freed
 * when he leaves (release_base, release_room).
 */

// What the client keeps of a base while the player is at it.
struct LocationBaseState
{
	MirrorDatabase<MissionVendorProperties> missions;
	MirrorDatabase<NewsBroadcastProperties> news;
	LocationMarket market;
	unsigned int news_item = -1;		// the news item picked at random (-1: none)
	unsigned int start_room = 0;		// the room the server set (set_start_room)
};

// What the client keeps of a room while the player is in it.
struct LocationRoomState
{
	MirrorDatabase<CharacterProperties> characters;
	MirrorDatabase<ScriptBehavior> behaviors;
	MirrorDatabase<AmbientScriptProperties> ambients;
};

namespace
{
	// The message the inventory window gets when the base's goods change.
	// (As shipped: no inventory window handles it.)
	const unsigned int INVENTORY_GOODS_CHANGED = 0x4B;

	// The controller is made when the program starts and never destroyed.
	// The shipped one was a static object whose destructor ran shutdown()
	// at exit; by then Support_Shutdown has already released everything, and
	// what was left (the NavBar's window looked up) would reach the windows of
	// Interface/Win3D, which the exit may have destroyed already.
	LocationController& MakeLocationController()
	{
		static LocationController* controller = new LocationController;
		return *controller;
	}

	// The server's records did not come: single player ends the game, else
	// the connection counts as lost.
	void SynchronizationFailed()
	{
		if (SinglePlayer())
		{
			Main_ReturnToIntro();
		}
		else
		{
			serverConnectionLost = true;
		}
	}

	// The base's object in the player's system (CreateID of its nickname; 0:
	// none, or no server).
	unsigned int FindBaseObject(unsigned int base)
	{
		if (g_pServer != nullptr)
		{
			const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
			Universe::ISystem::Object object;
			const unsigned int objects = system->get_object_count();
			for (unsigned int i = 0; i < objects; i++)
			{
				if (system->get_object(i, object) && object.baseID == base)
				{
					return CreateID(object.nickname.data);
				}
			}
		}
		return 0;
	}
}

LocationController& locationController = MakeLocationController();

RoomObject* LocationController_GetRoom()
{
	if (!IsNullID(locationController.room))
	{
		return locationController.find_room(locationController.room)->control;
	}
	return nullptr;
}

BaseCamera* LocationController_GetCamera()
{
	RoomObject* room = LocationController_GetRoom();
	if (room == nullptr)
	{
		return nullptr;
	}
	return room->get_camera();
}

LocationController::LocationController()
{
	// (The shipped object was static: these two started zeroed.)
	base_object = 0;
	base_entered = false;
	offline = false;
	reset();
}

LocationController::~LocationController()
{
	shutdown();
}

void LocationController::reset()
{
	base = 0;
	room = 0;
	current_base = nullptr;
	current = nullptr;
	pending_location = 0;
	pending_sounds = false;
	elapsed = 0.0f;
	delay = 0.0f;
	changing_location = false;
}

void LocationController::refresh_inventory()
{
	Win3D* window = Win3D_Find("NN_Inventory");
	if (window != nullptr && window->as_control() != nullptr)
	{
		window->as_control()->handle_message(INVENTORY_GOODS_CHANGED, 0, 0);
	}
}

void LocationController::force_release_room(LocationRoomEntry& entry)
{
	const unsigned int location = entry.data->roomID;
	LocationRoomEntry* room_entry = find_room(location);
	if (room_entry->refs > 0)
	{
		release_room(location);
		room_entry->refs = 0;
	}
}

void LocationController::force_release_base(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	if (entry->refs > 0)
	{
		release_base(base_id);
		entry->refs = 0;
	}
}

void LocationController::shutdown()
{
	for (LocationBaseEntry& entry : bases)
	{
		for (LocationRoomEntry& room_entry : entry.rooms)
		{
			force_release_room(room_entry);
		}
		force_release_base(entry.data->get_base_id());
	}
	bases.clear();
	room_map.clear();
	base_map.clear();
	NavBar_Close();
}

void LocationController::startup()
{
	for (BaseData* data : BaseDataList_get()->baseDataList)
	{
		LocationBaseEntry entry;
		entry.data = data;
		entry.state = nullptr;
		entry.refs = 0;
		for (RoomData* room_data : data->roomDataList)
		{
			LocationRoomEntry room_entry;
			room_entry.data = room_data;
			room_entry.state = nullptr;
			room_entry.control = nullptr;
			room_entry.refs = 0;
			entry.rooms.push_back(room_entry);
		}
		bases.push_back(entry);
	}

	for (LocationBaseEntry& entry : bases)
	{
		base_map.insert(std::make_pair(entry.data->get_base_id(), &entry));
		for (LocationRoomEntry& room_entry : entry.rooms)
		{
			room_map.insert(std::make_pair(room_entry.data->roomID, &room_entry));
		}
	}
}

void LocationController::update(float dt)
{
	if (!IsNullID(pending_location))
	{
		elapsed += dt;
		if (elapsed >= delay)
		{
			go_to_location(pending_location);
			if (pending_sounds)
			{
				play_room_sounds(pending_location);
			}
			pending_location = 0;
			pending_sounds = false;
		}
	}
}

LocationBaseEntry* LocationController::find_base(unsigned int base_id)
{
	auto it = base_map.find(base_id);
	if (it != base_map.end())
	{
		return it->second;
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not find base id %d\n", __FILE__, __LINE__,
		base_id);
	return nullptr;
}

LocationRoomEntry* LocationController::find_room(unsigned int location)
{
	auto it = room_map.find(location);
	if (it != room_map.end())
	{
		return it->second;
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not find location id %d\n", __FILE__,
		__LINE__, location);
	return nullptr;
}

LocationBaseState* LocationController::base_state(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	return entry != nullptr ? entry->state : nullptr;
}

LocationRoomState* LocationController::room_state(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	return entry != nullptr ? entry->state : nullptr;
}

LocationBaseEntry* LocationController::find_location_base(unsigned int location)
{
	RoomData* data = BaseDataList_get()->get_unloaded_room_data(location);
	if (data != nullptr)
	{
		return find_base(data->baseID);
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not find location %d\n", __FILE__, __LINE__,
		location);
	return nullptr;
}

void LocationController::unref_room(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	if (entry != nullptr && --entry->refs == 0)
	{
		release_room(location);
	}
}

void LocationController::acquire_base(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	BaseData* data = entry->data;
	entry->state = new LocationBaseState;
	for (LocationRoomEntry& room_entry : entry->rooms)
	{
		room_entry.data->load();
	}
	if (offline)
	{
		return;
	}

	LocationBaseState* state = entry->state;
	state->missions.reset();
	state->news.reset();
	if (g_pServer != nullptr)
	{
		g_pServer->BaseInfoRequest(base_id, clientID, true);
	}
	if (!state->missions.synchronize() || !state->news.synchronize())
	{
		SynchronizationFailed();
		return;
	}

	const int count = state->news.count();
	if (count > 0)
	{
		state->news_item = state->news.at(rand() * count / (RAND_MAX + 1))->get_key();
	}
	else
	{
		state->news_item = -1;
	}
	state->market.init(data->get_price_variance(), nullptr);

	// The base's object marked visited.
	base_object = FindBaseObject(base_id);
	if (base_object != 0)
	{
		unsigned char visited = 0;
		Player_GetVisitedState(base_object, visited);
		visited |= 0x1E;
		Player_SetVisitedState(base_object, visited, true);
	}
	StoryStar_ForgetLastObjective();
}

void LocationController::release_base(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->BaseInfoRequest(base_id, clientID, false);
	}
	for (LocationRoomEntry& room_entry : entry->rooms)
	{
		room_entry.data->unload();
	}
	delete entry->state;
	entry->state = nullptr;
}

void LocationController::acquire_room(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	const unsigned int base_id = find_base(entry->data->baseID)->data->get_base_id();
	entry->state = new LocationRoomState;
	entry->state->characters.reset();
	entry->state->behaviors.reset();
	entry->state->ambients.reset();
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->LocationInfoRequest(location, clientID, true);
	}
	entry->control = new RoomObject;
	entry->control->init(base_id, location);
	if (!offline)
	{
		if (!entry->state->characters.synchronize() || !entry->state->behaviors.synchronize()
			|| !entry->state->ambients.synchronize())
		{
			SynchronizationFailed();
			return;
		}
	}
	entry->control->enter();
	NavBar_Open();
}

void LocationController::release_room(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->LocationInfoRequest(location, clientID, false);
	}
	delete entry->control;
	entry->control = nullptr;
	delete entry->state;
	entry->state = nullptr;
}

BaseData* LocationController::get_base_data(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	return entry != nullptr ? entry->data : nullptr;
}

bool LocationController::is_room_loaded(unsigned int location)
{
	RoomData* data = get_room_data(location);
	return data != nullptr && data->loaded;
}

RoomData* LocationController::get_room_data(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	return entry != nullptr ? entry->data : nullptr;
}

RoomObject* LocationController::get_current_room()
{
	if (!IsNullID(room))
	{
		return find_room(room)->control;
	}
	return nullptr;
}

unsigned int LocationController::location_id(unsigned int base_id, const char* room_name)
{
	return MakeLocationID(base_id, room_name);
}

LocationMarket* LocationController::get_market(unsigned int base_id)
{
	LocationBaseState* state = base_state(base_id);
	return state != nullptr ? &state->market : nullptr;
}

void LocationController::set_start_room(unsigned int base_id, unsigned int start_room)
{
	LocationBaseState* state = base_state(base_id);
	if (state != nullptr)
	{
		state->start_room = start_room;
	}
}

MirrorDatabase<NewsBroadcastProperties>* LocationController::get_news(unsigned int base_id)
{
	LocationBaseState* state = base_state(base_id);
	return state != nullptr ? &state->news : nullptr;
}

void LocationController::update_news_broadcast(const NewsBroadcastProperties& news)
{
	LocationBaseState* state = base_state(news.base);
	if (state != nullptr)
	{
		state->news.update(news);
	}
}

void LocationController::destroy_news_broadcast(unsigned int base_id, unsigned int key)
{
	LocationBaseState* state = base_state(base_id);
	if (state != nullptr)
	{
		state->news.destroy(key);
	}
}

void LocationController::complete_news_broadcast_list(unsigned int base_id)
{
	LocationBaseState* state = base_state(base_id);
	if (state != nullptr)
	{
		state->news.complete();
	}
}

MirrorDatabase<MissionVendorProperties>* LocationController::get_missions(unsigned int base_id)
{
	LocationBaseState* state = base_state(base_id);
	return state != nullptr ? &state->missions : nullptr;
}

void LocationController::update_mission_computer(const MissionVendorProperties& mission)
{
	LocationBaseState* state = base_state(mission.base);
	if (state != nullptr)
	{
		state->missions.update(mission);
	}
}

void LocationController::destroy_mission_computer(unsigned int base_id, unsigned int key)
{
	LocationBaseState* state = base_state(base_id);
	if (state != nullptr)
	{
		state->missions.destroy(key);
	}
}

void LocationController::complete_mission_computer_list(unsigned int base_id)
{
	LocationBaseState* state = base_state(base_id);
	if (state != nullptr)
	{
		state->missions.complete();
	}
}

MirrorDatabase<CharacterProperties>* LocationController::get_characters(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	return state != nullptr ? &state->characters : nullptr;
}

// The room's RoomObject places the character.
void LocationController::update_character(const CharacterProperties& character)
{
	LocationRoomEntry* entry = find_room(character.room);
	if (entry == nullptr)
	{
		return;
	}
	if (entry->state != nullptr)
	{
		entry->state->characters.update(character);
	}
	if (entry->control != nullptr)
	{
		entry->control->update_character(character);
	}
}

void LocationController::destroy_character(unsigned int location, unsigned int key)
{
}

void LocationController::complete_character_list(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	if (state != nullptr)
	{
		state->characters.complete();
	}
}

MirrorDatabase<ScriptBehavior>* LocationController::get_script_behaviors(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	return state != nullptr ? &state->behaviors : nullptr;
}

void LocationController::update_script_behavior(const ScriptBehavior& behavior)
{
	LocationRoomState* state = room_state(behavior.room);
	if (state != nullptr)
	{
		state->behaviors.update(behavior);
	}
}

void LocationController::destroy_script_behavior(unsigned int location, unsigned int key)
{
	LocationRoomState* state = room_state(location);
	if (state != nullptr)
	{
		state->behaviors.destroy(key);
	}
}

void LocationController::complete_script_behavior_list(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	if (state != nullptr)
	{
		state->behaviors.complete();
	}
}

MirrorDatabase<AmbientScriptProperties>* LocationController::get_ambient_scripts(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	return state != nullptr ? &state->ambients : nullptr;
}

void LocationController::update_ambient_script(const AmbientScriptProperties& script)
{
	LocationRoomState* state = room_state(script.room);
	if (state != nullptr)
	{
		state->ambients.update(script);
	}
}

void LocationController::destroy_ambient_script(unsigned int location, unsigned int key)
{
	LocationRoomState* state = room_state(location);
	if (state != nullptr)
	{
		state->ambients.destroy(key);
	}
}

void LocationController::complete_ambient_script_list(unsigned int location)
{
	LocationRoomState* state = room_state(location);
	if (state != nullptr)
	{
		state->ambients.complete();
	}
}

void LocationController::enter_base_at_start(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	if (entry == nullptr)
	{
		return;
	}
	enter_base(base_id);
	unsigned int start = entry->state->start_room;
	if (start == 0)
	{
		if (g_pServer != nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"Failed to get start location\n");
		}
		start = entry->data->get_start_location();
	}
	play_room_sounds(start);
	go_to_location(start);
}

void LocationController::leave_base(unsigned int base_id)
{
	if (!IsNullID(room))
	{
		leave_room(room);
	}
	LocationBaseEntry* entry = find_base(base_id);
	if (entry != nullptr && --entry->refs == 0)
	{
		release_base(base_id);
	}
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->BaseExit(base_id, clientID);
	}
	base = 0;
	NavBar_Close();
}

void LocationController::leave_current_base()
{
	if (!IsNullID(base))
	{
		leave_base(base);
	}
}

void LocationController::enter_base(unsigned int base_id)
{
	LocationBaseEntry* entry = find_base(base_id);
	if (entry == nullptr)
	{
		return;
	}
	base = base_id;
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->BaseEnter(base_id, clientID);
	}
	if (entry->refs == 0)
	{
		acquire_base(base_id);
	}
	entry->refs++;
}

BaseData* LocationController::get_current_base_data()
{
	return get_base_data(base);
}

unsigned int LocationController::location_base_id(unsigned int location)
{
	if (location != 0)
	{
		LocationBaseEntry* entry = find_location_base(location);
		if (entry != nullptr)
		{
			return entry->data->get_base_id();
		}
	}
	return 0;
}

void LocationController::go_to_location(unsigned int location)
{
	LocationRoomEntry* entry = find_room(location);
	if (entry == nullptr)
	{
		return;
	}
	changing_location = true;
	const unsigned int from = location_base_id(room);
	const unsigned int to = location_base_id(location);
	if (from != 0 && to != 0 && from != to)
	{
		leave_base(from);
		enter_base(to);
		Player_SetBase(to);
		Player_SetLocation(location);
		MissionBriefing_SetBase(to);
	}
	else if (!IsNullID(room))
	{
		leave_room(room);
	}

	room = location;
	current_base = find_location_base(location);
	current = entry;
	elapsed = 0.0f;
	delay = 0.0f;
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->LocationEnter(location, clientID);
	}

	if (entry->refs == 0)
	{
		acquire_room(room);
	}
	entry->refs++;
	changing_location = false;
}

void LocationController::leave_room(unsigned int location)
{
	ArrivalText_Close();
	unref_room(room);
	if (!offline && g_pServer != nullptr)
	{
		g_pServer->LocationExit(location, clientID);
	}
	room = 0;
	current_base = nullptr;
	current = nullptr;
	refresh_inventory();
}

void LocationController::go_to_location_later(unsigned int location, float seconds, bool play_sounds)
{
	pending_location = location;
	pending_sounds = play_sounds;
	elapsed = 0.0f;
	delay = seconds;
}

void LocationController::play_room_sounds(unsigned int location)
{
	RoomData* data = get_room_data(location);
	if (data == nullptr)
	{
		return;
	}
	ID_String music = data->music;
	ID_String ambience = data->ambientSound;
	if (!base_entered)
	{
		if (!data->musicLooped)
		{
			music.clear();
		}
		if (!data->ambientSoundLooped)
		{
			ambience.clear();
		}
	}
	Sound_PlayMusic(music, data->musicLooped, -1.0f);
	Sound_PlayAmbience(ambience, data->ambientSoundLooped, -1.0f);
	base_entered = false;
	const float fade = ScriptSequenceController::default_fade_time();
	scriptSequences.set_volume(-96.0f);
	scriptSequences.fade_volume(0.0f, fade);
}

void LocationController::draw_current_room()
{
	if (current != nullptr && current->control != nullptr)
	{
		current->control->draw_room();
	}
}

unsigned int LocationController::get_base_name()
{
	BaseData* data = get_current_base_data();
	if (data == nullptr)
	{
		return 0;
	}
	Universe::IBase* universe_base = Universe::get_base(data->get_base_id());
	if (universe_base == nullptr)
	{
		return 0;
	}
	return universe_base->get_name();
}

unsigned int LocationController::get_base_object()
{
	return base_object;
}
