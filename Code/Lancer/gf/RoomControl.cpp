#include <math.h>
#include <stdio.h>
#include <string.h>

#include <iterator>
#include <list>
#include <set>

#include <Common/AmbientScriptInfo.h>
#include <Common/AmbientScriptProperties.h>
#include <Common/CharPlaceInfo.h>
#include <Common/Common.h>
#include <Common/FlashLightSetInfo.h>
#include <Common/RoomLightInfo.h>
#include <Common/RoomPropInfo.h>
#include <Common/RtcSlider.h>
#include <Common/ScriptBehavior.h>
#include <Common/SetpointProperties.h>
#include <Alchemy/IAlchemy.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <FLMaterials/IFLAppearance.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>
#include <x86math/Quaternion.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Letterbox.h"
#include "cmn/MaterialBatcher.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderStates.h"
#include "gf/LocationController.h"
#include "gf/PropObject.h"
#include "gf/RoomControl.h"
#include "gf/ScriptLight.h"
#include "gf/ScriptScene.h"
#include "gf/ScriptSequence.h"
#include "gf/ShipObject.h"
#include "Interface/KeyMap.h"
#include "network/ServerConnect.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "supt/BaseCamera.h"
#include "supt/LightBulb.h"
#include "supt/LightsCamera.h"
#include "supt/Support.h"
#include "supt/SupportHandler.h"

/*
 * gf/RoomControl.cpp
 *
 * The room of a base the player is in: the room data's set model and its
 * animation scripts, the props, lights and flash light bulbs, the characters
 * the server describes, the ships (gf/RoomShips), the ambient scripts (the
 * room data's and the server's) and the scripts played when the room is
 * entered, the objects drawn by their sort groups with the room's lighting,
 * and the camera with its moves between the room data's cameras
 * ("Camera_Track_N" for the NavBar). The buttons are gf/RoomControlHotspot.cpp's.
 */

namespace
{
	// The kinds of the ambient scripts (AmbientScriptInfo::type,
	// AmbientScriptProperties::type).
	enum AmbientScriptType
	{
		AMBIENT_SCRIPT = 1,
		AMBIENT_TRAFFIC = 2,
		AMBIENT_ONCE = 3,
	};

	// The camera's place and lens.
	RoomCameraState GetCameraState(BaseCamera* camera)
	{
		RoomCameraState state;
		state.orient.set(camera->get_orientation());
		state.pos = camera->get_position();
		state.fov = camera->get_fovx();
		state.znear = camera->get_znear();
		state.zfar = camera->get_zfar();
		return state;
	}

	RoomCameraState GetCameraState(const RoomCameraInfo* info)
	{
		RoomCameraState state;
		state.orient.set(info->csys.orient);
		state.pos = info->csys.pos;
		state.fov = info->fov;
		state.znear = info->znear;
		state.zfar = info->zfar;
		return state;
	}

	void SetCameraState(BaseCamera* camera, const RoomCameraState& state)
	{
		BaseCamera_SetTransform(camera, Transform(Matrix(state.orient), state.pos));
		BaseCamera_SetFov(camera, state.fov);
		BaseCamera_SetZNear(camera, state.znear);
		BaseCamera_SetZFar(camera, state.zfar);
	}

	// Whether two camera states are the same (within small tolerances).
	bool IsSameCameraState(const RoomCameraState& a, const RoomCameraState& b)
	{
		const Vector d = a.pos - b.pos;
		if (fabs(d.x) >= 1e-7f || fabs(d.y) >= 1e-7f || fabs(d.z) >= 1e-7f || fabs(a.fov - b.fov) >= 1e-4f ||
			fabs(a.znear - b.znear) >= 1e-7f || fabs(a.zfar - b.zfar) >= 1e-7f)
		{
			return false;
		}
		const Quaternion q = a.orient - b.orient;
		return fabs(q.x) < 1e-5f && fabs(q.y) < 1e-5f && fabs(q.z) < 1e-5f && fabs(q.w) < 1e-5f;
	}

	// The room data's or the server's ambient script appended to its kind's
	// list.
	void AddAmbientScript(RoomObject* room, unsigned int type, const char* name, bool loop)
	{
		RoomScriptList* list;
		switch (type)
		{
		case AMBIENT_SCRIPT:
			list = &room->ambient_scripts;
			break;
		case AMBIENT_TRAFFIC:
			list = &room->ambient_scripts2;
			break;
		case AMBIENT_ONCE:
			list = &room->ambient_scripts3;
			break;
		default:
			return;
		}
		if (list->count == static_cast<int>(std::size(list->names)))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many ambient scripts, %s ignored", __FILE__, __LINE__, name);
			return;
		}
		malloc_strcpy(&list->names[list->count], name);
		list->loop[list->count] = loop;
		list->count++;
	}

	// The scripts of a list started, each as a sequence of its own.
	void StartAmbientScripts(RoomObject* room, const RoomScriptList& list, bool referable, int type, bool looping)
	{
		for (int i = 0; i < list.count; i++)
		{
			ScriptSequence* sequence = scriptSequences.create(room, referable);
			sequence->add_script(list.names[i], type);
			sequence->set_binding_method(0);
			sequence->set_looping(looping);
			sequence->set_letterbox(false);
			sequence->set_place_entities(true);
			sequence->set_restore_camera(false);
			sequence->set_camera_priority(0);
			sequence->set_sequence_volume(list.loop[i]);
			sequence->start();
		}
	}

	void FreeAmbientScripts(RoomScriptList& list)
	{
		for (int i = 0; i < list.count; i++)
		{
			malloc_strfree(&list.names[i]);
		}
	}

	// The room's default depth, cull and blend states (before the objects and
	// before the effects).
	void SetDefaultStates()
	{
		glDepthFunc(D3DCMP_LESS);
		glEnable(GL_DEPTH_TEST);
		glDepthMask(TRUE);
		glEnable(GL_CULL_FACE);
		glEnable(GL_BLEND);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}

	// The engine's IFLAppearance (false: none).
	bool GetAppearance(COMPTR<IFLAppearance>& appearance)
	{
		return DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK;
	}

	// Whether the light bulbs are drawn (the effects option, the flash lights
	// option above 0).
	bool AreBulbsDrawn()
	{
		return GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_FLASHLIGHTS) > 0;
	}
}

RoomObject::RoomObject()
	: SupportObject(nullptr)
{
	base = 0;
	room = 0;
	base_data = nullptr;
	room_data = nullptr;
	for (int& script : scripts)
	{
		script = -1;
	}
	light_count = 0;
	for (SceneLight*& light : lights)
	{
		light = nullptr;
	}
	active_light_count = 0;
	for (SceneLight*& light : active_lights)
	{
		light = nullptr;
	}
	ambient = Vector(0.0f, 0.0f, 0.0f);
	SceneFog_Reset();
	single_light = 0;
	use_single_light = false;
	camera = nullptr;
	behavior_started = false;
	scripts_started = false;
	sequence_ended = false;
	character_selected = false;
	for (CharacterObject*& character : characters)
	{
		character = nullptr;
	}
	prop_count = 0;
	for (PropObject*& prop : props)
	{
		prop = nullptr;
	}
	for (LightBulb*& bulb : bulbs)
	{
		bulb = nullptr;
	}
	bulb_count = 0;
	clear_buttons();
	for (RoomScriptList* list : { &ambient_scripts, &ambient_scripts2, &ambient_scripts3 })
	{
		for (int i = 0; i < 16; i++)
		{
			list->names[i] = nullptr;
			list->loop[i] = true;
		}
		list->count = 0;
	}
	moving = false;
	track = 0;
	skippable_move = false;
}

RoomObject::~RoomObject()
{
	scriptSequences.clear();

	FreeAmbientScripts(ambient_scripts);
	FreeAmbientScripts(ambient_scripts2);
	FreeAmbientScripts(ambient_scripts3);

	delete_buttons();

	if (room_data->flashlightSets.count() > 0)
	{
		for (int i = 0; i < bulb_count; i++)
		{
			delete bulbs[i];
			bulbs[i] = nullptr;
		}
		bulb_count = 0;
	}

	// The set's animation scripts belong to the set's prop.
	for (int i = 0; i < prop_count; i++)
	{
		if (props[i]->is_room_set())
		{
			animations.scripts = -1;
			script_set = -1;
		}
		delete props[i];
		props[i] = nullptr;
	}
	prop_count = 0;

	for (int i = 0; i < 64; i++)
	{
		delete_character(i);
	}

	BaseCamera_Destroy(camera);
	camera = nullptr;

	for (int i = 0; i < light_count; i++)
	{
		DestroySceneLight(lights[i]);
	}
	light_count = 0;
	active_light_count = 0;

	for (int i = 0; i < room_data->numScripts; i++)
	{
		animations.release_script(scripts[i]);
	}
	animations.release();
	instance = -1;
	script_set = -1;
	room_data->unfixup();

	FadeToBlack_SetAlpha(1.0f);
}

void RoomObject::init(unsigned int base_id, unsigned int room_id)
{
	base = base_id;
	room = room_id;
	base_data = locationController.get_base_data(base_id);
	room_data = locationController.get_room_data(room);
	instance = -1;
	script_set = -1;
	create_props();
	room_data->fixup(instance);
	if (script_set != -1)
	{
		animations.set_scripts(script_set);
	}
	create_scripts();

	light_count = room_data->lights.count();
	if (light_count > static_cast<int>(std::size(lights)))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many room lights, %d ignored", __FILE__, __LINE__,
			light_count - static_cast<int>(std::size(lights)));
		light_count = static_cast<int>(std::size(lights));
	}
	for (int i = 0; i < light_count; i++)
	{
		const RoomLightInfo* light = room_data->lights[i];
		lights[i] = CreateSceneLight(light->csys, *reinterpret_cast<const D3DLIGHT8*>(light->d3dLight), light->dir, light->lightGroup);
	}

	// The camera at the room data's.
	const RoomCameraInfo* info = room_data->get_camera_info();
	camera = BaseCamera_CreateDefault();
	BaseCamera_SetTransform(camera, info->csys.get_transform());
	BaseCamera_SetFov(camera, info->fov);
	BaseCamera_SetZNear(camera, info->znear);
	BaseCamera_SetZFar(camera, info->zfar);

	character_slots.init(room_data->placements);
	create_light_bulbs();
	ships.init(this, locationController.get_market(base));
	create_buttons();

	FadeToBlack_Fade(0.0f, 1.0 / fadeTime);
	Letterbox_Set(0.0f, 3.0f);
	Mouse_SetEnabled(true);
	add(USER_CANCEL);
	Mouse_SetCursor("arrow", false);
	Support_FreezeTime();
	SupportHandler_ResetHotspot();
	SupportHandler_Clear();
}

void RoomObject::create_scripts()
{
	for (int i = 0; i < room_data->numScripts; i++)
	{
		const int index = animations.find(room_data->scripts[i]);
		if (index == -1)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: animation name %s is not present in room mesh", __FILE__, __LINE__,
				room_data->scripts[i]);
			continue;
		}

		scripts[i] = animations.create(instance, index);
		const unsigned int flags = room_data->scriptLoops[i] ? Animation::LOOP : Animation::FORWARD;
		DALib::Anim->script_start(scripts[i], flags, -2.0f, 1.0f, 0, 1.0f, 1.0f, nullptr);
	}
}

void RoomObject::update_camera(float dt)
{
	if (!moving)
	{
		return;
	}

	time += dt;
	if ((ScriptSequence_GetTransitions() && skippable_move) || time > duration)
	{
		// At the end.
		moving = false;
		interfaceMoving = false;
		SetCameraState(camera, target);
		if (callback != nullptr)
		{
			callback(user1, user2, false);
		}
		return;
	}

	// Eased in and out.
	const float t = 1.0f - (static_cast<float>(cos(time / duration * PI)) + 1.0f) * 0.5f;
	RoomCameraState state;
	state.pos = (target.pos - start.pos) * t + start.pos;
	state.orient = slerp(start.orient, target.orient, t);
	state.fov = (target.fov - start.fov) * t + start.fov;
	state.znear = (target.znear - start.znear) * t + start.znear;
	state.zfar = (target.zfar - start.zfar) * t + start.zfar;
	SetCameraState(camera, state);
}

CharacterObject* RoomObject::find_character(unsigned int key)
{
	const int index = find_character_index(key);
	return index != -1 ? characters[index] : nullptr;
}

CharacterObject* RoomObject::find_player_character()
{
	for (CharacterObject* character : characters)
	{
		if (character != nullptr && character->place != nullptr && character->place->occupancy == 1)
		{
			return character;
		}
	}
	return nullptr;
}

CharacterObject* RoomObject::find_character_by_type(int type)
{
	for (CharacterObject* character : characters)
	{
		if (character != nullptr && character->type == type)
		{
			return character;
		}
	}
	return nullptr;
}

CharacterObject* RoomObject::find_character_at(const char* name)
{
	for (CharacterObject* character : characters)
	{
		if (character == nullptr || character->place == nullptr)
		{
			continue;
		}

		SetpointProperties setpoint;
		setpoint.extract_from_name(character->place->name);
		if (_stricmp(setpoint.role.c_str(), name) == 0)
		{
			return character;
		}
	}
	return nullptr;
}

void RoomObject::delete_character(int index)
{
	if (characters[index] == nullptr)
	{
		return;
	}

	if (characters[index]->place_index != -1)
	{
		character_slots.release(characters[index]->place_index);
	}
	delete characters[index];
	characters[index] = nullptr;
}

void RoomObject::update_character(const CharacterProperties& properties)
{
	if (properties.room != room || !CharacterInfo_HasCostume(properties.costume))
	{
		return;
	}

	const int index = find_character_index(properties);
	if (index == -1)
	{
		// A character more than the table holds is left out.
		const int free = find_free_character_index();
		if (free != -1)
		{
			characters[free] = character_slots.create(properties, this);
		}
	}
	else
	{
		CharacterObject* character = characters[index];
		character->properties = properties;
		character->update_hotspot();
		character->play_script(properties.script.c_str(), false);
	}
}

bool RoomObject::find_behavior(unsigned int* character, unsigned int* behavior)
{
	*character = 0;
	*behavior = static_cast<unsigned int>(-1);
	bool found = false;
	MirrorDatabase<CharacterProperties>* properties = locationController.get_characters(room);
	MirrorDatabase<ScriptBehavior>* behaviors = locationController.get_script_behaviors(room);
	const int count = properties->count();
	for (int i = 0; i < count; i++)
	{
		const CharacterProperties* props = properties->at(i);
		if (props->behavior == -1)
		{
			continue;
		}

		const ScriptBehavior* script = behaviors->find(props->behavior);
		if (script != nullptr && script->autoplay)
		{
			*character = props->get_key();
			*behavior = script->get_key();
			found = true;
		}
	}
	return found;
}

void RoomObject::create_props()
{
	prop_count = 0;
	for (int i = 0; i < room_data->props.count(); i++)
	{
		const RoomPropInfo* info = room_data->props[i];
		if (!RtcSlider::is_enabled(info->priority))
		{
			continue;
		}
		if (prop_count == static_cast<int>(std::size(props)))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many room props, %s ignored", __FILE__, __LINE__, info->name);
			continue;
		}

		PropDesc desc;
		desc.archetype = info->templateName;
		desc.name = info->name;
		desc.category = info->category;
		desc.csys = info->csys;
		desc.loadout = info->loadout;
		PropObject* prop = new PropObject(this, desc);
		prop->set_ambient_lit(info->thornFlag2);
		prop->set_lit(info->thornFlag4);
		prop->set_fog(info->fog);
		prop->set_room_set(info->hardpoint);
		prop->set_light_group(info->lightGroup);
		prop->set_sort_group(info->sortGroup);
		prop->set_render_type(info->renderType);
		prop->set_running_lights(info->runningLights);
		props[prop_count++] = prop;

		// The room's set.
		if (info->hardpoint)
		{
			instance = prop->get_instance();
			script_set = prop->get_script_set();
		}
	}
}

PropObject* RoomObject::find_prop(const char* name)
{
	for (int i = 0; i < prop_count; i++)
	{
		if (strcmp(props[i]->name.c_str(), name) == 0)
		{
			return props[i];
		}
	}
	return nullptr;
}

void RoomObject::add_prop(PropObject* prop)
{
	props[prop_count++] = prop;
}

void RoomObject::create_light_bulbs()
{
	for (int i = 0; i < room_data->flashlightSets.count(); i++)
	{
		const FlashLightSetInfo* set = room_data->flashlightSets[i];
		if (set->lightCount <= 0)
		{
			continue;
		}

		// One blink after the other along the set, then the pause.
		const float period = (set->lightCount - 1) * set->gap + set->endPause;
		float step = 0.0f;
		if (period > 0.0f)
		{
			step = set->gap / period;
		}
		for (int j = 0; j < set->lightCount; j++)
		{
			if (bulb_count == static_cast<int>(std::size(bulbs)))
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many flash lights", __FILE__, __LINE__);
				return;
			}
			bulbs[bulb_count] = new LightBulb(set->color, Vector(0.0f, 0.0f, 0.0f), period, -(j * step), set->blink, set->scale * 0.25f,
				set->scale);
			bulbs[bulb_count]->set_frame(set->lightCsys[j]);
			bulb_count++;
		}
	}
}

void RoomObject::start_scripts()
{
	// The room data's ambient scripts (under their sliders), then the
	// server's.
	for (int i = 0; i < room_data->ambientScripts.count(); i++)
	{
		const AmbientScriptInfo* info = room_data->ambientScripts[i];
		if (RtcSlider::is_enabled(info->priority))
		{
			AddAmbientScript(this, info->type, info->name, true);
		}
	}

	MirrorDatabase<AmbientScriptProperties>* list = locationController.get_ambient_scripts(room);
	const int count = list->count();
	for (int i = 0; i < count; i++)
	{
		const AmbientScriptProperties* script = list->at(i);
		AddAmbientScript(this, script->type, script->name.c_str(), script->loop);
	}

	StartAmbientScripts(this, ambient_scripts, true, 0, true);
	StartAmbientScripts(this, ambient_scripts2, false, 5, false);
	StartAmbientScripts(this, ambient_scripts3, false, 0, false);

	unsigned int character;
	unsigned int behavior;
	if (!find_behavior(&character, &behavior))
	{
		if (ships.play_landing_script())
		{
			scripts_started = true;
		}

		// The goods cart's script (with the player's ship in the room).
		if (ShipObject_GetPlayer() != nullptr)
		{
			const char* script = room_data->goodscartScript;
			if (script != nullptr && RtcSlider::is_enabled(room_data->goodscartID))
			{
				ScriptSequence* sequence = scriptSequences.create(this, false);
				sequence->add_script(script);
				sequence->set_room_props(true);
				sequence->set_binding_method(0);
				sequence->set_letterbox(true);
				sequence->set_place_entities(true);
				sequence->set_restore_camera(true);
				sequence->set_camera_priority(0);
				sequence->set_transition(true);
				sequence->start();
				scripts_started = true;
			}
		}

		// The characters' placement scripts.
		for (CharacterObject* entry : characters)
		{
			if (entry == nullptr || entry->place_index == -1)
			{
				continue;
			}

			const char* script = character_slots.placements[entry->place_index].place->startScript;
			if (script == nullptr || *script == '\0')
			{
				continue;
			}

			ScriptSequence* sequence = scriptSequences.create(this, false);
			if (sequence != nullptr)
			{
				sequence->add_script(script);
				sequence->bindings.add(entry, nullptr);
				sequence->set_binding_method(1);
				sequence->set_letterbox(true);
				sequence->set_place_entities(true);
				sequence->set_restore_player(false);
				sequence->set_restore_camera(true);
				sequence->set_camera_priority(0);
				sequence->set_fade_ambience(false);
				sequence->set_fade_music(false);
				sequence->set_transition(true);
				sequence->start();
			}
			scripts_started = true;
		}
	}
	RoomShips::set_landing(false);
}

bool RoomObject::has_landing_script()
{
	return ships.has_landing_script();
}

void RoomObject::update(double dt)
{
	const float delta = static_cast<float>(dt);
	update_camera(delta);

	// A sequence ended: the character of the flagged behavior is selected
	// (once).
	if (sequence_ended)
	{
		if (!behavior_started)
		{
			unsigned int key = 0;
			unsigned int behavior = static_cast<unsigned int>(-1);
			if (find_behavior(&key, &behavior))
			{
				CharacterObject* character = find_character(key);
				if (character != nullptr)
				{
					CharacterInfo_StartBehavior(character, this, character->place, behavior, nullptr, 0);
					g_pServer->GFObjSelect(key, clientID);
					character_selected = true;
				}
			}
			behavior_started = true;
		}
		sequence_ended = false;
	}

	if (AreBulbsDrawn())
	{
		for (int i = 0; i < bulb_count; i++)
		{
			bulbs[i]->update(delta);
		}
	}
	update_buttons(delta);
}

void RoomObject::enter()
{
	start_scripts();

	// Unless a landing or character script plays, the character of a flagged
	// behavior is selected.
	if (!scripts_started && !behavior_started)
	{
		unsigned int key = 0;
		unsigned int behavior = static_cast<unsigned int>(-1);
		if (find_behavior(&key, &behavior))
		{
			CharacterObject* character = find_character(key);
			if (character != nullptr)
			{
				CharacterInfo_StartBehavior(character, this, character->place, behavior, nullptr, 0);
				g_pServer->GFObjSelect(key, clientID);
				character_selected = true;
			}
		}
		behavior_started = true;
	}
}

void RoomObject::on_sequence_ended()
{
	sequence_ended = true;
}

bool RoomObject::handle(int event)
{
	if (event != USER_CANCEL || !moving)
	{
		return false;
	}

	// The camera's move ends at once.
	moving = false;
	interfaceMoving = false;
	SetCameraState(camera, target);
	if (callback != nullptr)
	{
		callback(user1, user2, false);
	}
	return true;
}

void RoomObject::light_object(SupportObject* object)
{
	DALib::Pipeline->set_render_state(D3DRS_FOGENABLE, SceneFog_IsOn() && object->fog);

	// The ambient colour: the object's scene's, else the room's.
	if (object->is_ambient_lit())
	{
		const int* color = object->get_ambient_color();
		if (color == nullptr)
		{
			LightsCamera_SetAmbient(ambient.x, ambient.y, ambient.z);
		}
		else
		{
			LightsCamera_SetAmbient(color[0] * (1.0f / 255), color[1] * (1.0f / 255), color[2] * (1.0f / 255));
		}
	}
	else
	{
		LightsCamera_SetAmbient(0.0f, 0.0f, 0.0f);
	}

	if (object->lit)
	{
		LightsCamera_LightInstance(active_lights, active_light_count, object->get_instance(), object->light_group, camera);
	}
	else
	{
		LightsCamera_LightsOff();
	}
}

void RoomObject::draw_object(SupportObject* object)
{
	const INSTANCE_INDEX object_instance = object->get_instance();
	if (object_instance == -1)
	{
		return;
	}

	light_object(object);

	// The shadow glare: away from the room's glare source, or along its
	// direction.
	COMPTR<IFLAppearance> appearance;
	const bool has_appearance = GetAppearance(appearance);
	if (RtcSlider::is_enabled("shadow_glare") && room_data->hasGlareSource)
	{
		Vector direction;
		if (room_data->glareSourceDirectional)
		{
			direction = room_data->glareSourceDirection;
		}
		else
		{
			direction = DALib::Engine->get_position(object_instance) - room_data->glareSourcePosition;
			direction.normalize();
		}
		if (has_appearance)
		{
			appearance->set_glare_direction(direction, room_data->glareSourceColor);
		}
	}
	else if (has_appearance)
	{
		appearance->set_glare(0);
	}

	switch (object->get_render_type())
	{
	case 0:
		{
			// With an environment map (when the options use them).
			IMaterial* material = nullptr;
			if (object->envmap && PerfOptions::GetEnumOption(PerfOptions::USE_ENVIRONMENT_MAPS) > 0.0f && has_appearance &&
				appearance->get_material(APPEARANCE_ENVMAP, &material) >= GR_OK)
			{
				appearance->set_value(object->get_instance(), reinterpret_cast<uintptr_t>("envmapbasic"));
			}
			DALib::Renderer->render_instance(camera, object_instance, 1.0f, RF_RELATIVE_LOD, nullptr, material);
		}
		break;
	case 1:
		if (has_appearance)
		{
			appearance->render_starsphere(camera, object_instance);
		}
		break;
	case 2:
		if (has_appearance)
		{
			appearance->render_backdrop(camera, object_instance);
		}
		break;
	default:
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Invalid render type %d\n", __FILE__, __LINE__,
			object->get_render_type());
		break;
	}

	if (has_appearance)
	{
		appearance->set_glare(0);
	}
}

void RoomObject::draw_shadow(INSTANCE_INDEX shadow_instance, float floor_height, bool character)
{
	if (!GetConfigOption(CONFIG_SHADOWS) || !RtcSlider::is_enabled("shadow_glare") || !room_data->hasShadowSource)
	{
		return;
	}

	COMPTR<IFLAppearance> appearance;
	if (GetAppearance(appearance))
	{
		AppearanceInstance item;
		item.instance = shadow_instance;
		item.floor_height = floor_height;
		if (character)
		{
			appearance->render_character_shadows(camera, &item, 1, -1);
		}
		else
		{
			appearance->render_object_shadows(camera, &item, 1, -1);
		}
	}
}

void RoomObject::setup_lights(BaseCamera* camera)
{
	if (!GetConfigOption(CONFIG_LIGHTING))
	{
		return;
	}

	if (use_single_light)
	{
		ambient = Vector(0.0f, 0.0f, 0.0f);
		active_lights[0] = lights[single_light];
		active_light_count = 1;
		return;
	}

	// The room data's and the scripts' lights that are on.
	ambient = room_data->ambientColor;
	active_light_count = 0;
	for (int i = 0; i < light_count; i++)
	{
		if (lights[i] != nullptr && lights[i]->light != nullptr && active_light_count < 128)
		{
			active_lights[active_light_count++] = lights[i];
		}
	}
	const int count = GetSceneLightCount();
	for (int i = 0; i < count; i++)
	{
		SceneLight* light = GetSceneLight(i);
		if (light != nullptr && light->light != nullptr && active_light_count < 128)
		{
			active_lights[active_light_count++] = light;
		}
	}
}

void RoomObject::draw_room()
{
	BatcherEvents_Enable();
	glViewportCamera(camera, __FILE__, __LINE__);
	glCamera(camera);
	SetDefaultStates();
	setup_lights(camera);
	SceneFog_Apply();

	// The room's objects: the sort groups they are in, then each group's.
	std::list<SupportObject*>* all = SupportObject::all();
	std::set<signed char> groups;
	for (SupportObject* object : *all)
	{
		if (object->SupportObject::room == this)
		{
			groups.insert(object->get_sort_group());
		}
	}

	auto for_each_object = [&](auto draw)
	{
		for (signed char group : groups)
		{
			for (SupportObject* object : *all)
			{
				if (object->SupportObject::room == this && object->get_sort_group() == group)
				{
					draw(object);
				}
			}
		}
	};

	// The objects, lit through the material batcher's events.
	for_each_object([this](SupportObject* object)
	{
		BatcherEvents_SetObject(this, object);
		object->draw(camera);
		BatcherEvents_ClearObject();
	});
	BatcherEvents_Disable();

	for_each_object([this](SupportObject* object)
	{
		object->draw_lights(camera);
	});

	if (AreBulbsDrawn())
	{
		DrawLightBulbs(bulbs, bulb_count, camera);
	}

	SetDefaultStates();
	LightsCamera_SetAmbient(1.0f, 1.0f, 1.0f);
	LightsCamera_LightsOff();

	// The effects: the objects', then the scripts'.
	ScopedRenderState dither(DALib::Pipeline, D3DRS_DITHERENABLE, FALSE);
	if (DALib::Alchemy->begin() >= GR_OK)
	{
		for_each_object([this](SupportObject* object)
		{
			object->draw_effects(camera);
		});
		scriptSequences.draw(this, camera);
		DALib::Alchemy->end();
	}
}

bool RoomObject::move_camera(const char* name, RoomCameraCallback function, uintptr_t value1, uintptr_t value2)
{
	if (moving)
	{
		return false;
	}

	const RoomCameraInfo* info = find_camera(name);
	if (info == nullptr)
	{
		return false;
	}

	moving = true;
	interfaceMoving = true;
	time = 0.0f;
	duration = 2.0f;
	target = GetCameraState(info);
	start = GetCameraState(camera);
	callback = function;
	user1 = value1;
	user2 = value2;

	// There already: no move (and no callback).
	if (IsSameCameraState(start, target))
	{
		moving = false;
		interfaceMoving = false;
	}
	return moving;
}

bool RoomObject::is_camera_at(const char* name)
{
	const RoomCameraInfo* info = find_camera(name);
	return info != nullptr && IsSameCameraState(GetCameraState(camera), GetCameraState(info));
}

bool RoomObject::next_camera_track(bool forward, RoomCameraCallback function, uintptr_t value1, uintptr_t value2, bool skip)
{
	char name[256];
	if (track == 0)
	{
		track = 1;
	}
	else if (forward)
	{
		// The next track, else the first again.
		track++;
		sprintf(name, "Camera_Track_%d", track);
		if (skip && is_camera_at(name))
		{
			return next_camera_track(forward, function, value1, value2, false);
		}
		if (move_camera(name, function, value1, value2))
		{
			return true;
		}
		track = 1;
	}
	else
	{
		// The previous track; before the first, the last.
		track--;
		if (track == 0)
		{
			do
			{
				track++;
				sprintf(name, "Camera_Track_%d", track);
			}
			while (find_camera(name) != nullptr);
			track--;
		}
	}

	sprintf(name, "Camera_Track_%d", track);
	if (skip && is_camera_at(name))
	{
		return next_camera_track(forward, function, value1, value2, false);
	}
	return move_camera(name, function, value1, value2);
}

bool RoomObject::set_camera(const char* name)
{
	moving = false;
	interfaceMoving = false;
	const RoomCameraInfo* info = find_camera(name);
	if (info == nullptr)
	{
		return false;
	}

	target = GetCameraState(info);
	start = GetCameraState(camera);
	SetCameraState(camera, target);
	return true;
}

void RoomObject::stop_camera()
{
	moving = false;
	interfaceMoving = false;
}

bool RoomObject::is_camera_moving()
{
	return moving;
}
