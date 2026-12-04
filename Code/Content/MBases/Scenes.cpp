#include <Common/CharacterDescriptions.h>

#include "BaseScripts.h"
#include "MBases/MBases.h"

/*
 * Scenes.cpp
 *
 * The scenes of the bases: a mission script plays a scene script
 * (SceneInfo) in a room; its actors become characters (or the characters
 * already standing at their fixtures join it), the first actor speaks the
 * scene's lines, and the scene keeps its characters and the spots it
 * reserved until it ends.
 */

std::map<int, BaseInfo*> BaseInfo::scenes;
int BaseInfo::next_scene_id = 1;

namespace
{
	// The lines of a scene in the order they are said, with the type of each
	// script line.
	struct SceneLine
	{
		int id;									// SceneString::id
		int type;
	};

	const SceneLine SCENE_LINES[] =
	{
		{ 1, 0 },								// walkup
		{ 0, 0 },								// greet
		{ 2, 0 },								// action
		{ 3, 0 },								// offer
		{ 4, 1 },								// decision
		{ 5, 2 },								// accept
		{ 6, 3 },								// decline
	};
}

int BaseInfo::start_scene(const SceneInfo& info, unsigned int client, unsigned int user)
{
	const int id = next_scene_id++;

	Scene scene;
	scene.base = this;
	scene.id = id;
	scene.client = client;
	scene.location = info.location;
	scenes.insert(std::map<int, BaseInfo*>::value_type(id, this));

	// The behaviour of the speaker: the scene's lines and what follows it.
	CharacterBehaviorDescription behavior;
	behavior.location = info.location;
	behavior.rtc = info.rtc;
	behavior.autoplay = info.autoplay;
	behavior.skippable = false;
	behavior.bindCharacter = false;
	behavior.placeEntities = true;
	for (const SceneLine& line : SCENE_LINES)
	{
		AddScriptString(behavior, info.get_string(line.id), line.type);
	}
	behavior.numCharacters = 0;
	behavior.relocateLocation = info.relocate_location;
	behavior.startRoom = info.start_room;
	behavior.text1.begin_mad_lib(info.text);
	behavior.text1.end_mad_lib();
	behavior.offerType = info.get_string(3) != nullptr ? 3 : 5;
	behavior.user = user;
	behavior.client = client;
	behavior.responseType = 0;

	// The spots the scene reserves.
	RoomInfo& room = rooms[info.location];
	scene.users.reserve(info.users.size());
	for (int spot : info.users)
	{
		room.add_user(client, spot);
		scene.users.push_back(spot);
	}

	// The actors, the last first: actor 0, the speaker, ends up at the front
	// of the scene's characters and gets the behaviour.
	for (int i = static_cast<int>(info.actors.size()) - 1; i >= 0; i--)
	{
		const SceneActor& actor = info.actors[i];
		std::list<Character>::iterator character;

		const bool found = actor.fixture.len != 0 && room.find_character(actor.fixture, client, character);
		if (!found)
		{
			CharacterInfo character_info;
			character_info.client = client;
			character_info.individual_name = actor.npc->individual_name;
			character_info.affiliation = actor.npc->affiliation;
			character_info.costume = actor.npc->costume;
			character_info.voice = actor.npc->voice;
			character_info.location = info.location;
			character_info.placement = actor.placement;
			character_info.fixture = actor.fixture;
			character_info.posture = actor.name.c_str();

			Character new_character;
			new_character.create(character_info);
			behavior.fixtures[i] = actor.fixture;
			behavior.characters[i] = new_character.handle;
			character = place_character(new_character, info.location);
		}
		else
		{
			character->refs++;
			behavior.fixtures[i] = character->fixture;
			behavior.characters[i] = character->handle;
		}

		behavior.numCharacters++;
		if (i == 0)
		{
			const unsigned long behavior_id = pub::GF::CharacterBehaviorCreate(behavior);
			character->set_offer(Offer());
			character->set_behavior(behavior_id);
		}
		else if (character->offer.type == Offer::NONE)
		{
			character->set_behavior(static_cast<unsigned long>(-1));
		}

		scene.characters.insert(scene.characters.begin(), character);
	}

	running_scenes.push_back(scene);
	return id;
}

void BaseInfo::end_scene(int id, const std::vector<SceneActor>* keep)
{
	for (std::list<Scene>::iterator it = running_scenes.begin(); it != running_scenes.end(); ++it)
	{
		if (it->id == id)
		{
			it->end(keep);
			running_scenes.erase(it);
			break;
		}
	}
	scenes.erase(id);
}

void Scene::end(const std::vector<SceneActor>* keep)
{
	// The speaker loses the scene's behaviour unless 'keep' has an actor at
	// its fixture. (The shipped code read the speaker of a scene without
	// characters as well, when 'keep' was given.)
	if (!characters.empty())
	{
		std::list<Character>::iterator speaker = characters.front();
		bool kept = false;
		if (keep != nullptr)
		{
			for (const SceneActor& actor : *keep)
			{
				if (speaker->fixture == actor.fixture.data)
				{
					kept = true;
					break;
				}
			}
		}

		if (!kept)
		{
			speaker->set_behavior(static_cast<unsigned long>(-1));
		}
	}

	for (std::list<Character>::iterator character : characters)
	{
		base->release_character(id, character, keep);
	}
	characters.clear();

	// The spots the scene reserved are free again.
	RoomInfo* room = base->find_room(location);
	for (int spot : users)
	{
		room->remove_user(client, spot);
	}
	users.clear();
}
