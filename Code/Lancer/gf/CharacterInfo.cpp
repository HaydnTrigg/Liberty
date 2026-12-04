#include <Core/Immortal.h>
#include <string.h>

#include <Common/CharPlaceInfo.h>
#include <Common/CharacterProperties.h>
#include <Common/Common.h>
#include <Common/Costume.h>
#include <Common/CostumeDescriptions.h>
#include <Common/RoomData.h>
#include <Common/ScriptBehavior.h>
#include <Common/SetpointInfo.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IAnim.h>

#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/LocationController.h"
#include "gf/RoomControl.h"
#include "gf/ScriptSequence.h"
#include "nn/Player.h"

/*
 * gf/CharacterInfo.cpp
 *
 * The characters of the rooms:
 *  - the manager of their animation scripts: the scripts of the costumes'
 *    script directories ([Animations] anim) by CreateID, each with its
 *    directory, loaded into one script set archetype of DALib::Anim while they
 *    are used (counted); the costumes' default scripts ([Animations] preload)
 *    are loaded at the start, the others when a character or a script asks
 *    for them (the requests in one go when a script sequence begins);
 *  - the placements of a room's characters and the characters made for them;
 *  - the player's character moved to a setpoint of the room, the frame of a
 *    script relative to a placement, and a character's script behavior
 *    started as a script sequence.
 */

namespace
{
	// The manager (made on its first use; its destructor lets go of what is
	// left).
	CharacterInfoManager& Manager()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<CharacterInfoManager> managerStorage;
		static CharacterInfoManager& manager = managerStorage;
		return manager;
	}

	// What the enumeration of a directory's scripts passes to the callback.
	struct ScriptEnumContext
	{
		CharacterInfoManager* manager;
		const std::string* path;		// the directory
	};

	// IAnimation2::enumerate_scripts_in_file's callback: a script of the
	// directory.
	void __cdecl AddScriptCallback(const char* name, void* misc)
	{
		ScriptEnumContext* context = static_cast<ScriptEnumContext*>(misc);
		context->manager->add_script(name, context->path);
	}

	// The placements' posture that is no character's place.
	constexpr int POSTURE_NONE = 3;

	// CharacterPlacements::create's character types: the player's, another
	// player's.
	constexpr int CHARACTER_PLAYER = 1;
	constexpr int CHARACTER_OTHER_PLAYER = 2;

	// CharacterInfo_StartBehavior's binding methods: the clicked character,
	// the behavior's characters by name.
	constexpr int BIND_CHARACTER = 1;
	constexpr int BIND_ACTORS = 2;
}

CharacterInfoManager::CharacterInfoManager()
{
	clear_set();
}

CharacterInfoManager::~CharacterInfoManager()
{
	shutdown();
}

void CharacterInfoManager::clear_set()
{
	handle = INVALID_SCRIPT_SET_ARCH;
}

void CharacterInfoManager::shutdown()
{
	paths.clear();
	scripts.clear();
	requests.clear();
	if (handle != INVALID_SCRIPT_SET_ARCH)
	{
		DALib::Anim->release_script_set_arch(handle);
		handle = INVALID_SCRIPT_SET_ARCH;
	}
}

CharacterScript* CharacterInfoManager::find(unsigned long id)
{
	auto it = scripts.find(id);
	return it != scripts.end() ? &it->second : nullptr;
}

SCRIPT_SET_ARCH CharacterInfoManager::load_scripts(unsigned int id)
{
	CharacterScript* script = find(id);
	if (script == nullptr)
	{
		return INVALID_SCRIPT_SET_ARCH;
	}

	// Loaded from its directory when it was not used.
	if (script->refs == 0)
	{
		IFileSystem* fs = nullptr;
		const char* path = script->path->c_str();
		DAEngine_create_filesystem(path, &fs, nullptr);
		if (fs != nullptr)
		{
			const char* name = script->name.c_str();
			DALib::Anim->load_scripts(handle, fs, &name, 1);
			DAEngine_release_filesystem(&fs);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to open %s\n", __FILE__, __LINE__, path);
		}
	}
	script->refs++;
	return handle;
}

void CharacterInfoManager::release_scripts(unsigned int id)
{
	CharacterScript* script = find(id);
	if (script != nullptr && --script->refs == 0)
	{
		const char* name = script->name.c_str();
		DALib::Anim->remove_scripts(handle, &name, 1);
	}
}

SCRIPT_SET_ARCH CharacterInfoManager::load_scripts(const char* name)
{
	return load_scripts(CreateID(name));
}

void CharacterInfoManager::release_scripts(const char* name)
{
	release_scripts(CreateID(name));
}

void CharacterInfoManager::add_script(const char* name, const std::string* path)
{
	CharacterScript script;
	script.name = name;
	script.id = CreateID(name);
	script.refs = 0;
	script.path = path;
	scripts.insert(std::make_pair(script.id, script));
}

const std::string* CharacterInfoManager::find_path(const char* path)
{
	for (const std::string& entry : paths)
	{
		if (strcmp(path, entry.c_str()) == 0)
		{
			return &entry;
		}
	}
	return nullptr;
}

void CharacterInfoManager::init(const CostumeDescriptions* costumes)
{
	handle = DALib::Anim->create_empty_script_set_arch();
	for (const std::string& directory : costumes->animations)
	{
		const char* dir = directory.c_str();
		if (find_path(dir) != nullptr)
		{
			continue;
		}

		paths.push_back(dir);
		IFileSystem* fs = nullptr;
		DAEngine_create_filesystem(dir, &fs, nullptr);
		if (fs != nullptr)
		{
			ScriptEnumContext context = { this, &paths.back() };
			DALib::Anim->enumerate_scripts_in_file(AddScriptCallback, fs, &context);
			DAEngine_release_filesystem(&fs);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to open %s\n", __FILE__, __LINE__, dir);
		}
	}
}

void CharacterInfoManager::request_scripts(const char* name)
{
	CharacterScript* script = find(CreateID(name));
	if (script != nullptr)
	{
		requests.push_back(script);
	}
}

void CharacterInfoManager::load_requested_scripts()
{
	const char* names[256];

	// The requests of one directory at a time (up to 256 to load).
	while (!requests.empty())
	{
		const std::string* path = nullptr;
		int count = 0;
		auto it = requests.begin();
		while (it != requests.end())
		{
			CharacterScript* script = *it;
			if (path == nullptr)
			{
				path = script->path;
			}
			if (path != script->path)
			{
				++it;
				continue;
			}
			if (count >= 256)
			{
				break;
			}
			if (script->refs == 0)
			{
				names[count++] = script->name.c_str();
			}
			script->refs++;
			it = requests.erase(it);
		}

		if (count > 0)
		{
			IFileSystem* fs = nullptr;
			const char* dir = path->c_str();
			DAEngine_create_filesystem(dir, &fs, nullptr);
			if (fs != nullptr)
			{
				DALib::Anim->load_scripts(handle, fs, names, count);
				DAEngine_release_filesystem(&fs);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to open %s\n", __FILE__, __LINE__, dir);
			}
		}
	}
}

CharacterInfoManager* CharacterInfo_GetManager()
{
	return &Manager();
}

void CharacterInfo_LoadScriptPaths()
{
	Manager().init(GetCostumeDescriptions());
}

void CharacterInfo_Shutdown()
{
	Manager().shutdown();
}

void CharacterInfo_LoadDefaultScripts()
{
	for (const std::string& name : GetCostumeDescriptions()->preloads)
	{
		Manager().load_scripts(name.c_str());
	}
}

void CharacterInfo_ResetScripts()
{
	CharacterInfoManager& manager = Manager();
	for (auto& entry : manager.scripts)
	{
		entry.second.refs = 0;
	}
	if (DALib::Anim != nullptr)
	{
		if (manager.handle != INVALID_SCRIPT_SET_ARCH)
		{
			DALib::Anim->release_script_set_arch(manager.handle);
			manager.handle = INVALID_SCRIPT_SET_ARCH;
		}
		manager.handle = DALib::Anim->create_empty_script_set_arch();
	}
}

void CharacterPlacements::init(const OwnerVector<CharPlaceInfo>& places)
{
	int count = 0;
	for (int i = 0; i < places.count(); i++)
	{
		if (places[i]->posture != POSTURE_NONE)
		{
			count++;
		}
	}
	placements.reserve(count);
	for (int i = 0; i < places.count(); i++)
	{
		const CharPlaceInfo* place = places[i];
		if (place->posture != POSTURE_NONE)
		{
			placements.push_back(CharacterPlacement { place, nullptr });
		}
	}
}

CharacterObject* CharacterPlacements::create(const CharacterProperties& properties, RoomObject* room)
{
	int type = properties.occupancy;
	if (properties.client != 0 && properties.client != clientID)
	{
		type = CHARACTER_OTHER_PLAYER;
	}

	// The free placement of its name, or of its type and posture.
	int index = -1;
	bool origin = false;
	if (!properties.placement.empty())
	{
		for (int i = 0; i < count(); i++)
		{
			if (placements[i].character == nullptr && placements[i].place->is_named(properties.placement.c_str()))
			{
				index = i;
				break;
			}
		}
	}
	else if (type == CHARACTER_PLAYER || type == CHARACTER_OTHER_PLAYER)
	{
		for (int i = 0; i < count(); i++)
		{
			const CharPlaceInfo* place = placements[i].place;
			if (placements[i].character == nullptr && static_cast<unsigned long>(type) == place->occupancy && properties.posture == place->posture)
			{
				index = i;
				break;
			}
		}
	}
	else
	{
		origin = true;
	}

	if (index != -1)
	{
		CharacterObject* character = CharacterInfo_Create(properties, placements[index].place, index, room, false, placements[index].place->csys);
		placements[index].character = character;
		return character;
	}
	if (origin)
	{
		Csys csys;
		csys.set_identity();
		return CharacterInfo_Create(properties, nullptr, -1, room, true, csys);
	}
	return nullptr;
}

void CharacterPlacements::release(int index)
{
	placements[index].character = nullptr;
}

bool CharacterInfo_HasCostume(const Costume& costume)
{
	return costume.head != 0 || costume.body != 0 || costume.leftHand != 0 || costume.rightHand != 0 || costume.accessories > 0;
}

CharacterObject* CharacterInfo_Create(const CharacterProperties& properties, const CharPlaceInfo* place, int index, RoomObject* room,
	bool unplaced, const Csys& csys)
{
	CharacterDesc desc;
	desc.properties = properties;
	desc.place = place;
	desc.index = index;
	desc.unplaced = unplaced;
	desc.csys.init(csys.pos, csys.orient);
	return new CharacterObject(room, desc);
}

Csys CharacterInfo_RelativeCsys(const Csys& from, const Csys& to)
{
	return to * from.get_inverse();
}

void CharacterInfo_PlacePlayer(const char* name)
{
	RoomObject* room = locationController.get_current_room();
	const OwnerVector<SetpointInfo>& setpoints = locationController.get_room_data(locationController.room)->setpoints;
	for (int i = 0; i < setpoints.count(); i++)
	{
		const SetpointInfo* setpoint = setpoints[i];
		if (_stricmp(setpoint->name, name) != 0)
		{
			continue;
		}

		CharacterObject* player = room->find_player_character();
		if (player != nullptr)
		{
			HANDLE deformable = player->model.deformable;
			DALib::Deform->set_position(deformable, setpoint->csys.pos);
			DALib::Deform->set_orientation(deformable, setpoint->csys.orient);
			player->set_floor_height(setpoint->csys.pos.y);
		}
		break;
	}
}

void CharacterInfo_StartBehavior(CharacterObject* character, RoomObject* room, const CharPlaceInfo* place, unsigned long behavior_id,
	void (*callback)(uintptr_t user1, uintptr_t user2, bool aborted), uintptr_t user)
{
	unsigned int room_id = 0;
	if (room != nullptr)
	{
		room_id = room->room;
	}
	const char* name = nullptr;
	if (place != nullptr)
	{
		name = place->name;
	}

	MirrorDatabase<ScriptBehavior>* behaviors = locationController.get_script_behaviors(room_id);
	const ScriptBehavior* behavior = behaviors != nullptr ? behaviors->find(behavior_id) : nullptr;
	if (behavior == nullptr)
	{
		return;
	}
	ScriptSequence* sequence = scriptSequences.create(room, false);
	if (sequence == nullptr)
	{
		return;
	}

	// The behavior's scripts, each with how the sequence goes on after it.
	Csys csys;
	csys.set_identity();
	for (int i = 0; i < behavior->numStrings; i++)
	{
		if (!behavior->strings[i].empty())
		{
			sequence->add_script(behavior->strings[i].c_str(), behavior->stringTypes[i], csys, nullptr);
		}
	}
	sequence->set_offer(behavior->offerType, behavior->user, behavior->responseType, behavior->text1, behavior->text2);

	// The actors: the character clicked, or the room's characters of the
	// behavior's handles by their fixtures' names.
	int binding;
	if (behavior->bindCharacter)
	{
		binding = BIND_CHARACTER;
		sequence->bindings.add(character, nullptr);
	}
	else
	{
		binding = BIND_ACTORS;
		for (int i = 0; i < behavior->numCharacters; i++)
		{
			sequence->bindings.add(room->find_character(behavior->characters[i]), behavior->fixtures[i].c_str());
		}
	}

	sequence->set_binding_method(binding);
	sequence->set_letterbox(true);
	sequence->set_place_entities(behavior->placeEntities);
	sequence->set_name(name);
	sequence->set_camera_priority(0);
	sequence->set_fade_ambience(true);
	sequence->set_fade_music(true);
	sequence->set_callback(callback, user, 0);
	sequence->location = behavior->relocateLocation;
	sequence->skippable = behavior->skippable;
	sequence->rtc = behavior->rtc;

	// A dealer's behavior ends with the transition.
	const int vendor = character != nullptr ? character->type : -1;
	sequence->set_transition(vendor == VENDOR_TRADER || vendor == VENDOR_SHIP_DEALER || vendor == VENDOR_EQUIPMENT_DEALER);
	sequence->start();
}
