#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <Common/CharacterProperties.h>
#include <Common/Common.h>
#include <Common/CostumeDescriptions.h>
#include <Common/PetalInterfaceDatabase.h>
#include <Common/RoomCameraInfo.h>
#include <Common/RoomData.h>
#include <Common/RtcSlider.h>
#include <Common/SetpointInfo.h>
#include <Common/SetpointProperties.h>
#include <DALib/DALib.h>

#include "cmn/FadeToBlack.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "gf/CharacterBindings.h"
#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/PropObject.h"
#include "gf/RoomControl.h"
#include "gf/Script.h"
#include "gf/ScriptCamera.h"
#include "gf/ScriptCompound.h"
#include "gf/ScriptDeformable.h"
#include "gf/ScriptLight.h"
#include "gf/ScriptMarker.h"
#include "gf/ScriptPsys.h"
#include "gf/ScriptScene.h"
#include "gf/ScriptSequence.h"
#include "gf/ScriptSound.h"
#include "gf/ShipObject.h"
#include "nn/NN_ArrivalText.h"
#include "supt/SupportObject.h"

/*
 * gf/Script.cpp
 *
 * A Thorn script played in a room for a script sequence. When it starts it
 * makes an entity class of gf/Script*.h for every entity of the script and
 * binds it to the script engine: the scene, markers and cameras (the
 * "special/" and "camera/" ones placed at the room's setpoints and cameras of
 * the trigger), the props and the player's ship, the actors (the player, a
 * vendor, a character bound by the sequence or one made for the script),
 * sounds, lights and particle systems. It loads the sounds of the script's
 * events, runs the engine each frame and fades to black at the end.
 */

namespace
{
	// The prefixes of the markers and cameras placed at the trigger's
	// setpoints and cameras.
	constexpr char SpecialMarkerPrefix[] = "special/";
	constexpr char SpecialCameraPrefix[] = "camera/";

	bool IsReference(const ThornEntity& entity)
	{
		return (entity.m_thornFlags & THORN_ENTITY_REFERENCE) != 0;
	}

	bool HasPrefix(const char* text, const char* prefix)
	{
		return _strnicmp(text, prefix, strlen(prefix)) == 0;
	}

	// How a sound of the script is played.
	SoundParams GetSoundParams(const ScriptSoundInfo& info, int offset)
	{
		SoundParams params;
		params.streamed = info.arch->is_streamed();
		params.is_3d = info.spatial;
		params.loop = info.loop;
		params.offset = offset;
		return params;
	}
}

ThornScript::ThornScript()
{
	reset();
}

// (The component array is freed with delete[]: the shipped code used
// delete, BUGS.md.)
ThornScript::~ThornScript()
{
	for (int i = 0; i < component_count; i++)
	{
		delete components[i];
		components[i] = nullptr;
	}
	delete[] components;
	components = nullptr;
}

void ThornScript::reset()
{
	csys.set_identity();
	room = nullptr;
	bindings = nullptr;
	engine = nullptr;
	duration = 0;
	finished = false;
	stopped = false;
	components = nullptr;
	component_count = 0;
	done = false;
	player_bound = false;
	player = nullptr;
	player_csys.set_identity();
	player_floor_height = 0;
	deformable = nullptr;
	binding_method = 0;
	looping = false;
	keep_script = false;
	place_entities = true;
	camera_priority = 0;
	fade_out = false;
	faded = false;
	trigger = nullptr;
	name = nullptr;
}

void ThornScript::set_owner(RoomObject* room, ScriptSequence* sequence)
{
	this->room = room;
	this->sequence = sequence;
}

// The entities let go of (the engine's and the sequence's), once.
void ThornScript::stop()
{
	if (stopped)
	{
		return;
	}

	stop_sounds();
	for (int i = 0; i < component_count; i++)
	{
		if (components[i] != nullptr)
		{
			components[i]->set_scene(nullptr);
			components[i]->stop();
			engine->release_entity(i);
		}
	}
	engine = nullptr;
	sequence->release_objects();
	bindings = nullptr;
	malloc_strfree(&trigger);
	malloc_strfree(&name);
	stopped = true;
}

Thorn_Component* ThornScript::create_scene(int index, const ThornEntity& entity)
{
	return new Thorn_Scene(csys, this, entity);
}

void ThornScript::place_marker(const ThornEntity& entity, Thorn_Component* marker)
{
	const char* label = entity.m_label;
	if (!HasPrefix(label, SpecialMarkerPrefix))
	{
		return;
	}

	SetpointProperties properties;
	properties.extract_from_name(trigger);
	properties.set_segment(label + strlen(SpecialMarkerPrefix));
	const char* setpoint = properties.combine_to_name();
	const SetpointInfo* info = room->room_data->find_setpoint_generic(setpoint, name);
	if (info == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Generic script %s applied on trigger %s uses special marker %s mapping to %s which not exist in setpoint layer\n",
			__FILE__, __LINE__, name, trigger, label, setpoint);
		return;
	}

	const Csys frame = csys.trans_to_frame(info->csys);
	marker->set_position(frame.pos);
	marker->set_orientation(frame.orient);
	if (_stricmp(label, "special/p") == 0)
	{
		if (SupportObject* player = room->find_player_character())
		{
			player->set_floor_height(frame.pos.y);
		}
	}
}

// A marker of the script, or the referenced one: a marker entity of the
// running scripts or else a setpoint of the room.
Thorn_Component* ThornScript::create_marker(int index, const ThornEntity& entity)
{
	if (!IsReference(entity))
	{
		Thorn_Marker* marker = new Thorn_Marker(csys, this, entity);
		marker->set_position(entity.m_position);
		marker->set_orientation(entity.m_orientation);
		return marker;
	}

	if (Thorn_Component* found = scriptSequences.find(K_ENTITY_MARKER, entity.m_label))
	{
		Thorn_MarkerReference* marker = new Thorn_MarkerReference(csys, this, entity);
		marker->reference = found;
		return marker;
	}

	Thorn_Marker* marker = new Thorn_Marker(csys, this, entity);
	const SetpointInfo* info = room->room_data->find_setpoint(entity.m_label, name);
	if (info != nullptr)
	{
		const Csys frame = csys.trans_to_frame(info->csys);
		marker->set_position(frame.pos);
		marker->set_orientation(frame.orient);
	}
	else
	{
		marker->set_position(entity.m_position);
		marker->set_orientation(entity.m_orientation);
	}
	return marker;
}

Thorn_Component* ThornScript::create_monitor(int index, const ThornEntity& entity)
{
	if (IsReference(entity))
	{
		return nullptr;
	}

	Thorn_Camera* camera = new Thorn_Camera(csys, this, entity);
	camera->create(room->camera, camera_priority, true);
	return camera;
}

void ThornScript::place_camera(const ThornEntity& entity, Thorn_Component* camera, const ThornCameraProperties& props)
{
	const char* label = entity.m_label;
	if (!HasPrefix(label, SpecialCameraPrefix))
	{
		return;
	}

	SetpointProperties properties;
	properties.extract_from_name(trigger);
	properties.set_segment(label + strlen(SpecialCameraPrefix));
	const char* remapped = properties.combine_to_name();
	const RoomCameraInfo* info = room->room_data->find_camera_generic(remapped, name);
	if (info == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find remapped special camera %s implied by special camera name %s and character hardpoint name %s\n",
			__FILE__, __LINE__, remapped, label, trigger);
		return;
	}

	const Csys frame = csys.trans_to_frame(info->csys);
	camera->set_position(frame.pos);
	camera->set_orientation(frame.orient);
	camera->set_h_fov(props.h_fov);
	camera->set_near_plane_distance(props.near_plane);
	camera->set_far_plane_distance(props.far_plane);
}

Thorn_Component* ThornScript::create_camera(int index, const ThornEntity& entity)
{
	Thorn_Camera* camera = new Thorn_Camera(csys, this, entity);
	camera->create(room->camera, camera_priority, false);
	return camera;
}

// A camera entity of the running scripts, else a camera of the room, else
// a reference to nothing.
Thorn_Component* ThornScript::create_camera_reference(int index, const ThornEntity& entity)
{
	if (Thorn_Component* found = scriptSequences.find(K_ENTITY_CAMERA, entity.m_label))
	{
		Thorn_CameraReference* camera = new Thorn_CameraReference(csys, this, entity);
		camera->reference = found;
		return camera;
	}

	const RoomCameraInfo* info = room->room_data->find_camera(entity.m_label, name);
	if (info != nullptr)
	{
		Thorn_Camera* camera = new Thorn_Camera(csys, this, entity);
		camera->create(room->camera, camera_priority, false);
		const ThornCameraProperties& props = static_cast<const ThornCameraEntity&>(entity).props;
		const Csys frame = csys.trans_to_frame(info->csys);
		camera->set_position(frame.pos);
		camera->set_orientation(frame.orient);
		camera->set_h_fov(props.h_fov);
		camera->set_near_plane_distance(props.near_plane);
		camera->set_far_plane_distance(props.far_plane);
		return camera;
	}

	Thorn_CameraReference* camera = new Thorn_CameraReference(csys, this, entity);
	camera->reference = nullptr;
	return camera;
}

// No entity for the player's ship when the player has none in the room.
Thorn_Component* ThornScript::create_compound(int index, const ThornEntity& entity)
{
	const int category = PetalInterfaceDatabase::get_category(ThornGetUserString(engine, index, "category"));
	if (category == PROP_SHIP && _stricmp(entity.m_templateName, PlayerShip) == 0 && ShipObject_GetPlayer() == nullptr)
	{
		return nullptr;
	}

	SupportObject* object;
	INSTANCE_INDEX instance;
	SCRIPT_SET_ARCH scripts;
	S32 object_category;
	Csys origin;
	bool owned;
	load_compound(index, object, instance, scripts, origin, object_category, owned);

	Thorn_Compound* compound = new Thorn_Compound(csys, origin, this, entity);
	compound->object = object;
	compound->set_instance(instance);
	compound->scripts = scripts;
	compound->category = object_category;
	compound->owned = owned;
	if (object != nullptr)
	{
		object->light_group = entity.m_lightGroup;
		object->sort_group = entity.m_sortGroup;
		object->render_type = ThornGetRenderType(&entity, name);
	}
	return compound;
}

// An actor: the entity's "Actor" names the player, a vendor or a character
// to bind.
Thorn_Component* ThornScript::create_deformable(int index, const ThornEntity& entity)
{
	if (IsReference(entity))
	{
		return nullptr;
	}

	char* actor = nullptr;
	if (const char* value = ThornGetUserString(engine, index, "Actor"))
	{
		actor = _strdup(value);
		_strlwr(actor);
	}

	CharacterObject* character = load_character(entity, actor);
	if (character == nullptr)
	{
		free(actor);
		return nullptr;
	}

	Thorn_Deformable* actor_entity = new Thorn_Deformable(csys, this, entity);
	actor_entity->character = character;
	character->light_group = entity.m_lightGroup;
	character->sort_group = entity.m_sortGroup;
	character->render_type = 0;
	malloc_strcpy(&actor_entity->name, entity.m_label);
	if (actor != nullptr && _stricmp(actor, "player") == 0)
	{
		player_bound = true;
		player = character;
		player_csys = actor_entity->get_frame();
		player_floor_height = character->get_floor_height();
		deformable = actor_entity->get_deformable();
	}
	free(actor);
	return actor_entity;
}

// A [Sound], or a line of the speaker's voice profile
// ("VoiceProfile/<line>").
Thorn_Component* ThornScript::create_sound(int index, const ThornEntity& entity)
{
	if (IsReference(entity))
	{
		return nullptr;
	}

	Thorn_Sound* sound = new Thorn_Sound(csys, this, entity);
	const bool spatial = (entity.m_thornFlags & THORN_3D_SOUND) != 0;

	const char* template_name = entity.m_templateName;
	const bool voice = HasPrefix(template_name, VoiceProfileName);
	if (voice)
	{
		template_name += strlen(VoiceProfileName) + 1;
	}
	sound->init(template_name, voice);

	if (voice)
	{
		const char* speaker = ThornGetUserString(engine, index, "speaker");
		if (speaker == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Voice profile sound %s in script %s needs a speaker property",
				__FILE__, __LINE__, entity.m_templateName, name);
		}
		sound->set_speaker(speaker);
	}
	sound->sequence_volume = sequence_volume;
	sound->set_spatial(spatial);
	return sound;
}

Thorn_Component* ThornScript::create_player_engine_sound(int index, const ThornEntity& entity)
{
	return new Thorn_PlayerEngineSound(csys, this, entity);
}

Thorn_Component* ThornScript::create_sound_reference(int index, const ThornEntity& entity)
{
	return new Thorn_SoundReference(csys, this, entity);
}

Thorn_Component* ThornScript::create_light(int index, const ThornEntity& entity)
{
	return new Thorn_Light(csys, this, entity);
}

Thorn_Component* ThornScript::create_light_reference(int index, const ThornEntity& entity)
{
	return new Thorn_LightReference(csys, this, entity);
}

Thorn_Component* ThornScript::create_psys(int index, const ThornEntity& entity)
{
	if (IsReference(entity))
	{
		return nullptr;
	}

	Thorn_Psys* psys = new Thorn_Psys(csys, this, entity);
	psys->set_effect(entity.m_templateName);
	return psys;
}

Thorn_Component* ThornScript::create_player_engine_psys(int index, const ThornEntity& entity)
{
	return new Thorn_PlayerEnginePsys(csys, this, entity);
}

// A reference is a prop of the room's set; the player's ship is the one in
// the room, mounted at its "HpMount"; any other compound is a prop made for
// the script.
void ThornScript::load_compound(int index, SupportObject*& object, INSTANCE_INDEX& instance, SCRIPT_SET_ARCH& scripts, Csys& origin,
	S32& category, bool& owned)
{
	object = nullptr;
	instance = -1;
	scripts = -1;
	origin.set_identity();
	owned = false;

	const ThornEntity* entity = engine->get_entity_data(index);
	if (IsReference(*entity))
	{
		PropObject* prop = room->find_prop(entity->m_label);
		if (prop == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find referenced prop %s in the set layer", __FILE__, __LINE__, entity->m_label);
			return;
		}
		object = prop;
		instance = prop->get_instance();
		scripts = prop->get_script_set();
		category = PROP_PROP;
		return;
	}

	category = PetalInterfaceDatabase::get_category(ThornGetUserString(engine, index, "category"));
	if (category == PROP_SHIP && _stricmp(entity->m_templateName, PlayerShip) == 0)
	{
		// (create_compound made sure there is one.)
		ShipObject* ship = ShipObject_GetPlayer();
		if (ship == nullptr)
		{
			GENERAL_ERROR("No player ship");
		}
		object = ship;
		instance = ship->get_instance();
		scripts = -1;
		origin = ShipObject_GetHardpointCsys(ship->get_hardpoints(), "HpMount", ship->get_instance());
		return;
	}

	PropDesc desc;
	desc.archetype = entity->m_templateName;
	desc.name = entity->m_label;
	desc.category = category;
	desc.csys.pos = entity->m_position;
	desc.csys.orient = entity->m_orientation;
	const char* loadout = ThornGetUserString(engine, index, "loadout");
	desc.loadout = loadout != nullptr ? loadout : "";

	PropObject* prop = new PropObject(room, desc);
	object = prop;
	instance = prop->get_instance();
	scripts = prop->get_script_set();
	category = PROP_PROP;
	owned = true;
	if (!room_props)
	{
		sequence->add_object(prop, desc.name.c_str());
	}
	else
	{
		room->add_prop(prop);
	}
}

// The player, a vendor (by the vendor's name), or else by the binding
// method: the first character bound, the one bound under the actor's name;
// failing that the sequence's character of that name or a new one in the
// entity's costume. The character is then driven by the script.
CharacterObject* ThornScript::load_character(const ThornEntity& entity, const char* actor)
{
	bool is_player = false;
	bool is_vendor = false;
	if (actor != nullptr)
	{
		is_player = _stricmp(actor, "player") == 0;
		is_vendor = _stricmp(actor, "bartender") == 0 || _stricmp(actor, "trader") == 0 || _stricmp(actor, "shipdealer") == 0
			|| _stricmp(actor, "equipment") == 0;
	}

	CharacterObject* character = nullptr;
	if (is_player)
	{
		character = room->find_player_character();
		if (character == nullptr)
		{
			GENERAL_ERROR("Player hardpoint is missing, so script cannot connect to the player.\n");
			return nullptr;
		}
	}
	else if (is_vendor)
	{
		character = room->find_character_at(actor);
		if (character == nullptr)
		{
			return nullptr;
		}
	}
	else
	{
		if (binding_method == 1)
		{
			character = bindings->first();
		}
		else if (binding_method == 2)
		{
			if (actor != nullptr)
			{
				character = bindings->find(actor);
			}
		}
		else if (binding_method != 0)
		{
			GENERAL_ERROR("Invalid character binding method\n");
		}

		if (character == nullptr)
		{
			character = static_cast<CharacterObject*>(sequence->find_character(actor));
		}
		if (character == nullptr)
		{
			CharacterProperties properties;
			GetCostumeDescriptions()->get_costume(entity.m_templateName, properties.costume);
			Csys frame;
			frame.pos = entity.m_position;
			frame.orient = entity.m_orientation;
			character = CharacterInfo_Create(properties, nullptr, -1, room, true, frame);
			sequence->add_character(character, actor);
		}
	}

	character->begin_scripted(keep_script);
	return character;
}

// The entity classes made, given the scene, linked (the speakers) and bound
// to the engine; then the entities that are not references set to the
// script's values and places.
void ThornScript::create_components()
{
	const int count = engine->get_entity_count();
	components = new Thorn_Component*[count];
	component_count = count;
	for (int i = 0; i < count; i++)
	{
		components[i] = nullptr;
	}

	Thorn_Component* scene = nullptr;
	for (int i = 0; i < count; i++)
	{
		const ThornEntity* entity = engine->get_entity_data(i);
		const bool reference = IsReference(*entity);
		const bool lit_ambient = (entity->m_thornFlags & THORN_LIT_AMBIENT) != 0;
		const bool lit_dynamic = (entity->m_thornFlags & THORN_LIT_DYNAMIC) != 0;
		const bool fog = ThornGetUserString(engine, i, "nofog") == nullptr;
		const bool running_lights = ThornGetUserString(engine, i, "running_lights") != nullptr;
		// An entity of a priority only while its slider is enabled.
		const char* priority = ThornGetUserString(engine, i, "priority");
		if (priority != nullptr && !RtcSlider::is_enabled(priority))
		{
			continue;
		}

		Thorn_Component* component = nullptr;
		switch (entity->m_entityType)
		{
		case K_ENTITY_SCENE:
			{
				float start;
				int string;
				const bool has_start = ThornGetUserFloat(engine, i, "TextStart", &start);
				const bool has_string = ThornGetUserInt(engine, i, "TextString", &string);
				if (has_start && has_string)
				{
					ArrivalText_ShowString(start, string);
				}
				// The scene's priority is the cameras'.
				if (priority != nullptr)
				{
					camera_priority = atoi(priority);
				}
				component = scene = create_scene(i, *entity);
			}
			break;

		case K_ENTITY_MARKER:
			component = create_marker(i, *entity);
			break;

		case K_ENTITY_SOUND:
			if (reference)
			{
				component = create_sound_reference(i, *entity);
			}
			else if (_stricmp(entity->m_templateName, PlayerShipSound) != 0)
			{
				component = create_sound(i, *entity);
			}
			else
			{
				component = create_player_engine_sound(i, *entity);
			}
			break;

		case K_ENTITY_DEFORMABLE:
			component = create_deformable(i, *entity);
			break;

		case K_ENTITY_COMPOUND:
			component = create_compound(i, *entity);
			break;

		case K_ENTITY_MONITOR:
			component = create_monitor(i, *entity);
			break;

		case K_ENTITY_CAMERA:
			component = reference ? create_camera_reference(i, *entity) : create_camera(i, *entity);
			break;

		case K_ENTITY_LIGHT:
			component = reference ? create_light_reference(i, *entity) : create_light(i, *entity);
			break;

		case K_ENTITY_PSYS:
			// A particle system without a priority only under the
			// "script_particles" slider; the hover effect only with a
			// player's ship.
			if (priority != nullptr || RtcSlider::is_enabled("script_particles"))
			{
				const char* template_name = entity->m_templateName;
				if (_stricmp(template_name, PlayerShipEngines) == 0)
				{
					component = create_player_engine_psys(i, *entity);
				}
				else if (_stricmp(template_name, PlayerShipHover) != 0 || ShipObject_GetPlayer() != nullptr)
				{
					component = create_psys(i, *entity);
				}
			}
			break;

		default:
			break;
		}

		if (component != nullptr)
		{
			component->set_lighting(lit_ambient, lit_dynamic, fog, running_lights);
		}
		components[i] = component;
	}

	for (int i = 0; i < count; i++)
	{
		if (components[i] != nullptr)
		{
			components[i]->set_scene(static_cast<Thorn_Scene*>(scene));
			components[i]->link(components, count);
		}
	}

	for (int i = 0; i < count; i++)
	{
		if (components[i] != nullptr)
		{
			engine->bind_entity(i, static_cast<ICompoundControl*>(components[i]));
			components[i]->entity_index = i;
		}
	}

	for (int i = 0; i < count; i++)
	{
		Thorn_Component* component = components[i];
		if (component == nullptr)
		{
			continue;
		}

		const ThornEntity* entity = engine->get_entity_data(i);
		if (component->is_background() || IsReference(*entity))
		{
			continue;
		}

		const ThornEntityType type = entity->m_entityType;
		if (type == K_ENTITY_CAMERA)
		{
			const ThornCameraProperties& props = static_cast<const ThornCameraEntity*>(entity)->props;
			component->set_h_fov(props.h_fov);
			component->set_near_plane_distance(props.near_plane);
			component->set_far_plane_distance(props.far_plane);
		}
		else if (type == K_ENTITY_SOUND)
		{
			component->set_properties(static_cast<const ThornSoundEntity*>(entity)->props, static_cast<U32>(-1));
		}

		if (place_entities)
		{
			if (type == K_ENTITY_COMPOUND || type == K_ENTITY_DEFORMABLE || type == K_ENTITY_CAMERA || type == K_ENTITY_SOUND
				|| type == K_ENTITY_PSYS)
			{
				component->set_position(entity->m_position);
				component->set_orientation(entity->m_orientation);
			}
			if (type == K_ENTITY_DEFORMABLE)
			{
				component->set_floor_height(static_cast<const ThornCompoundEntity*>(entity)->floor_height);
			}
		}

		if (type == K_ENTITY_MARKER)
		{
			place_marker(*entity, component);
		}
		else if (type == K_ENTITY_CAMERA)
		{
			place_camera(*entity, component, static_cast<const ThornCameraEntity*>(entity)->props);
		}
	}
}

// The sound of a START_SOUND event of a sound entity (not the player's
// engines).
bool ThornScript::get_sound_info(S32 event_id, ScriptSoundInfo& info)
{
	if (engine == nullptr)
	{
		return false;
	}

	const ThornEvent* event = engine->get_event_data(event_id);
	if (event->event_type != K_EVENT_START_SOUND)
	{
		return false;
	}

	info.start = event->event_time;
	info.end = event->event_time + event->duration;
	info.loop = (event->thorn_flags & THORN_LOOP_SOUND) != 0;

	const S32 index = event->entity_index1;
	const ThornEntity* entity = engine->get_entity_data(index);
	if (entity->m_entityType != K_ENTITY_SOUND || IsReference(*entity))
	{
		return false;
	}

	info.spatial = (entity->m_thornFlags & THORN_3D_SOUND) != 0;
	if (_stricmp(entity->m_templateName, PlayerShipSound) == 0)
	{
		return false;
	}

	Thorn_Sound* sound = static_cast<Thorn_Sound*>(components[index]);
	if (sound == nullptr)
	{
		return false;
	}
	info.arch = sound->arch;
	info.entity = sound;
	return true;
}

void ThornScript::load_sounds()
{
	if (engine == nullptr)
	{
		return;
	}

	const int count = engine->get_event_count();
	for (int i = 0; i < count; i++)
	{
		const ThornEvent* event = engine->get_event_data_by_index(i);
		ScriptSoundInfo info;
		info.entity = nullptr;
		info.start = 0;
		info.end = 0;
		if (get_sound_info(event->event_id, info))
		{
			sounds.push_back({ info, event->event_id, nullptr, false });
		}
	}
}

// The sounds loaded: a streamed one (a voice line) is made and preloaded,
// the others counted as used.
void ThornScript::start_sounds()
{
	for (ScriptSound& sound : sounds)
	{
		if (sound.loaded)
		{
			continue;
		}

		Archetype::ISound* arch = sound.info.arch;
		if (arch != nullptr)
		{
			if (!arch->is_streamed())
			{
				arch->AddRef();
			}
			else
			{
				const SoundParams params = GetSoundParams(sound.info, 0);
				Sound::Source* instance = nullptr;
				Sound_Play(arch, &params, &instance, true);
				sound.instance = instance;
			}
		}
		sound.loaded = true;
	}
}

// As shipped: the time left of the rebuff lines that have finished, not of
// those still playing (Thorn_Sound::is_finished, BUGS.md).
int ThornScript::get_sound_overrun()
{
	int overrun = 0;
	const U32 time = engine->get_current_time();
	for (const ScriptSound& sound : sounds)
	{
		if (sound.info.entity != nullptr && sound.info.entity->is_finished())
		{
			const int left = sound.info.end - time;
			if (left > overrun)
			{
				overrun = left;
			}
		}
	}
	return overrun;
}

void ThornScript::stop_sounds()
{
	for (ScriptSound& sound : sounds)
	{
		if (!sound.loaded)
		{
			continue;
		}

		Archetype::ISound* arch = sound.info.arch;
		if (arch != nullptr)
		{
			if (!arch->is_streamed())
			{
				arch->Release();
			}
			else if (sound.instance != nullptr)
			{
				sound.instance->stop();
				sound.instance->Release();
				sound.instance = nullptr;
			}
		}
		sound.loaded = false;
	}
}

void ThornScript::remove_sound(Sound::Source* sound)
{
	if (sound == nullptr)
	{
		return;
	}

	for (auto it = sounds.begin(); it != sounds.end(); ++it)
	{
		if (it->instance == sound)
		{
			sounds.erase(it);
			break;
		}
	}
}

// The event's preloaded stream started from the offset, else a new sound.
Sound::Source* ThornScript::play_sound(U32 id, int offset)
{
	for (ScriptSound& sound : sounds)
	{
		if (sound.event_id == static_cast<S32>(id))
		{
			if (sound.instance == nullptr)
			{
				break;
			}
			static_cast<Sound::StreamedSource*>(sound.instance)->start(sound.info.arch, offset);
			sound.loaded = false;
			return sound.instance;
		}
	}

	Sound::Source* instance = nullptr;
	ScriptSoundInfo info;
	if (get_sound_info(id, info))
	{
		const SoundParams params = GetSoundParams(info, offset);
		Sound_Play(info.arch, &params, &instance, false);
	}
	return instance;
}

void ThornScript::start(IScriptEngine* engine, const char* name, int binding_method, bool looping, bool keep_script,
	bool place_entities, int camera_priority, bool fade_out, const char* trigger, bool room_props, bool sequence_volume)
{
	this->engine = engine;
	this->binding_method = binding_method;
	this->looping = looping;
	this->keep_script = keep_script;
	this->place_entities = place_entities;
	this->camera_priority = camera_priority;
	this->room_props = room_props;
	this->fade_out = fade_out;
	faded = false;
	this->sequence_volume = sequence_volume;
	malloc_strcpy(&this->trigger, trigger);
	malloc_strfree(&this->name);
	malloc_strcpy(&this->name, name);

	if (engine != nullptr)
	{
		duration = engine->get_duration();
		create_components();
		load_sounds();
		start_sounds();
		engine->set_looping(looping);
		engine->start(0);
		engine->update(0);
	}
}

// Each frame: the engine runs on (by the sounds' overrun as well); the
// script is done at its end unless it loops. With fade_out the fade to black
// starts once the time left is within the fade time. A finished script is
// run to its end at once.
bool ThornScript::update(int ms)
{
	if (engine == nullptr)
	{
		done = true;
		return done;
	}

	if (!done)
	{
		if (!finished)
		{
			engine->update(ms + get_sound_overrun());
			const U32 time = engine->get_current_time();
			if (!looping && time >= duration)
			{
				done = true;
			}
			if (fade_out && !faded)
			{
				const float seconds = static_cast<float>((duration - time) * 0.001);
				if (seconds <= fadeTime)
				{
					if (seconds > 0.0)
					{
						FadeToBlack_Fade(1.0f, static_cast<float>(1.0 / seconds));
					}
					else
					{
						FadeToBlack_SetAlpha(1.0f);
					}
					faded = true;
				}
			}
		}
		else
		{
			engine->update(duration - engine->get_current_time());
			if (fade_out)
			{
				FadeToBlack_SetAlpha(1.0f);
				faded = true;
			}
			done = true;
			finished = false;
		}
	}

	if (done)
	{
		engine->update(100);
		if (fade_out)
		{
			FadeToBlack_SetAlpha(1.0f);
			faded = true;
		}
	}
	return done;
}

void ThornScript::restart()
{
	if (engine != nullptr)
	{
		engine->stop();
		engine->start(0);
	}
}

void ThornScript::draw(ICamera* camera)
{
	for (int i = 0; i < component_count; i++)
	{
		if (components[i] != nullptr)
		{
			components[i]->draw(camera);
		}
	}
}

void ThornScript::set_connected(int entity, bool connected)
{
	sequence->set_object_connected(components[entity]->get_instance(), connected);
}

void ThornScript::finish()
{
	finished = true;
}

void ThornScript::advance(float fraction)
{
	const U32 left = duration - engine->get_current_time();
	if (left != 0)
	{
		int ms = static_cast<int>(floor(left * fraction + 0.5));
		if (fraction >= 1.0)
		{
			ms++;
		}
		update(ms);
	}
}

INSTANCE_INDEX ThornScript_GetAncestor(INSTANCE_INDEX instance, int levels)
{
	for (; levels > 0; levels--)
	{
		instance = DALib::Engine->get_instance_parent(instance);
	}
	return instance;
}

void ThornScript_RequestMotionScripts(IScriptEngine* engine, bool request)
{
	if (engine == nullptr)
	{
		return;
	}

	const int count = engine->get_event_count();
	for (int i = 0; i < count; i++)
	{
		const ThornEvent* event = engine->get_event_data_by_index(i);
		if (event->event_type == K_EVENT_START_MOTION)
		{
			const char* script_name = static_cast<const ThornMotionEvent*>(event)->script_name;
			if (request)
			{
				CharacterInfo_GetManager()->request_scripts(script_name);
			}
			else
			{
				CharacterInfo_GetManager()->release_scripts(script_name);
			}
		}
	}
}

void ThornScript_FindBackgroundSounds(IScriptEngine* engine, bool* ambient, bool* music)
{
	if (ambient != nullptr)
	{
		*ambient = false;
	}
	if (music != nullptr)
	{
		*music = false;
	}
	if (engine == nullptr)
	{
		return;
	}

	const int count = engine->get_entity_count();
	for (int i = 0; i < count; i++)
	{
		const ThornEntity* entity = engine->get_entity_data(i);
		if (entity->m_entityType != K_ENTITY_SOUND)
		{
			continue;
		}
		if (_stricmp(entity->m_templateName, BackgroundAmbient) == 0)
		{
			if (ambient != nullptr)
			{
				*ambient = true;
			}
		}
		else if (_stricmp(entity->m_templateName, BackgroundMusic) == 0)
		{
			if (music != nullptr)
			{
				*music = true;
			}
		}
	}
}

void ThornScript_VisitEntities(IScriptEngine* engine, bool value)
{
	if (engine == nullptr)
	{
		return;
	}

	const int count = engine->get_entity_count();
	for (int i = 0; i < count; i++)
	{
		engine->get_entity_data(i);
	}
}
